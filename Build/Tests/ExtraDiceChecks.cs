using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BEPKeywordSet;
using HarmonyLib;
using LOR_DiceSystem;

internal static class ExtraDiceChecks
{
    internal static void Run()
    {
        var harmony = new Harmony("bep.fairytechutil.tests.void");
        try
        {
            var assembly = typeof(DiceUtilities).Assembly;
            foreach (string name in new[] { "Void_Die", "Void_DieRuntime" })
                foreach (var type in assembly.GetType("BEPKeywordSet." + name, true).GetNestedTypes(BindingFlags.NonPublic))
                    if (type.Name == "Patch_DieAbilities")
                    {
                        // GiveDamage also calls Unity's native graphics API. Exercise only the die event dispatcher.
                        harmony.Patch(AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.OnEventDiceAbility)),
                            prefix: new HarmonyMethod(type, "Prefix"));
                    }
                    else if (type.IsDefined(typeof(HarmonyPatch), false)) harmony.CreateClassProcessor(type).Patch();
            // The desktop CLR cannot JIT Unity's animation or call its RNG.
            harmony.Patch(AccessTools.Method(assembly.GetType("BEPKeywordSet.DieChange"), "Apply"),
                transpiler: new HarmonyMethod(typeof(ExtraDiceChecks), nameof(SkipAnimation)));
            harmony.Patch(AccessTools.Method(typeof(DiceStatCalculator), nameof(DiceStatCalculator.MakeDiceResult)),
                prefix: new HarmonyMethod(typeof(ExtraDiceChecks), nameof(Roll)));
            CheckVoid();
        }
        finally { harmony.UnpatchSelf(); }
        Console.WriteLine("PASS Void dice, roll modifiers, die ability suppression and per-copy conversion.");
    }

    private static IEnumerable<CodeInstruction> SkipAnimation(IEnumerable<CodeInstruction> source) =>
        source.MethodReplacer(AccessTools.Method(typeof(DiceUtilities).Assembly.GetType("BEPKeywordSet.DieChange_Presentation"), "Play"),
            AccessTools.Method(typeof(ExtraDiceChecks), nameof(NoAnimation)));

    private static void NoAnimation(BattlePlayingCardDataInUnitModel page, int index, List<DiceBehaviour> destination) { }

    private static bool Roll(int diceMin, int diceFace, ref int __result)
    {
        Program.Require(diceMin == 1 && diceFace == 1, "Void range changed before the roll.");
        __result = diceMin;
        return false;
    }

    private sealed class RollModifier : BattleUnitBuf
    {
        internal int Observed;
        public override void ChangeDiceResult(BattleDiceBehavior behavior, ref int diceResult) => diceResult = 17;
        public override void OnRollDice(BattleDiceBehavior behavior) => Observed = behavior.DiceVanillaValue;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckVoid()
    {
        var xml = new DiceCardXmlInfo(new LorId("test.void", 1));
        xml.DiceBehaviourList.Add(new DiceBehaviour { Type = BehaviourType.Atk, Detail = BehaviourDetail.Slash, Min = 3, Dice = 5 });
        xml.DiceBehaviourList.Add(new DiceBehaviour { Type = BehaviourType.Def, Detail = BehaviourDetail.Guard, Min = 2, Dice = 8 });
        var sibling = BattleDiceCardModel.CreatePlayingCard(xml);
        var owner = new BattleUnitModel(1) { faction = Faction.Enemy };
        ExplorationBehaviorChecks.InitializeUnit(owner);
        var modifier = new RollModifier();
        owner.bufListDetail.AddBuf(modifier);
        var page = new BattlePlayingCardDataInUnitModel { card = BattleDiceCardModel.CreatePlayingCard(xml), owner = owner };
        page.ResetCardQueue();
        var dice = page.GetDiceBehaviorList();
        var first = dice[0];
        // Prevent the desktop CLR from inlining the short patched AddAbility method.
        Action<DiceCardAbilityBase> add = first.AddAbility;
        add(new DiceCardAbility_immuneDestory());
        Program.Require(!DiceUtilities.TryChangeDieType(page, 2, ExtraDieType.Void) &&
            !DiceUtilities.TryChangeDieType(page, -1, ExtraDieType.Subtractive) &&
            !DiceUtilities.IsNonStandardDie(first) && first.abilityList.Count == 1,
            "Invalid die conversions must leave the page unchanged.");
        Program.Require(DiceUtilities.TryChangeDieType(page, 0, ExtraDieType.Void) &&
            DiceUtilities.TryChangeDieType(page, 0, ExtraDieType.Void) && DiceUtilities.IsVoidDie(first) &&
            !DiceUtilities.IsVoidDie(dice[1]) && !DiceUtilities.TryConvertToCoin(page, 0, 2),
            "A single Void conversion must be repeatable and resist temporary Coin overrides.");
        add(new DiceCardAbility_immuneDestory());
        Program.Require(first.abilityList.Count == 0, "Void kept or accepted a die ability.");
        first.abilityList.Add(new DiceCardAbility_immuneDestory()); // Simulate a script bypassing AddAbility.
        first.ApplyDiceStatBonus(new DiceStatBonus { min = 2, max = 4, face = 1, power = 9 });
        first.RollDice();
        Program.Require(first.abilityList.Count == 0, "A directly attached ability survived the Void roll.");
        first.UpdateDiceFinalValue();
        Program.Require(modifier.Observed == 1 && first.DiceVanillaValue == 1 && first.DiceResultValue == 1,
            "A Void roll changed or skipped the unit's roll callback.");
        Program.Require(DiceUtilities.TryChangeDieType(page, -1, ExtraDieType.Void), "All-dice conversion failed.");
        page.ResetCardQueue();
        dice = page.GetDiceBehaviorList();
        Program.Require(dice.Count == 2 && dice.All(DiceUtilities.IsVoidDie) && dice[1].Detail == BehaviourDetail.Guard &&
            sibling.GetBehaviourList()[0].Dice == 5 && sibling.GetBehaviourList()[1].Dice == 8,
            "Void failed to survive replay or changed a different copy of the page.");
        Program.Require(DiceUtilities.TryChangeDieType(page, 0, ExtraDieType.Normal) && !DiceUtilities.IsNonStandardDie(dice[0]) &&
            dice[0].GetDiceMin() == 3 && dice[0].GetDiceMax() == 5 && DiceUtilities.IsVoidDie(dice[1]),
            "Returning a Void die to Normal failed to restore its original range.");
    }
}
