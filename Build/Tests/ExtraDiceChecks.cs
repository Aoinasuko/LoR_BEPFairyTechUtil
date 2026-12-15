using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BEPKeywordSet;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;
using UnityEngine.UI;

internal static class ExtraDiceChecks
{
    internal static void Run()
    {
        var harmony = new Harmony("bep.fairytechutil.tests.void");
        try
        {
            var assembly = typeof(DiceUtilities).Assembly;
            foreach (string name in new[] { "Void_Die", "BEPExtraDice_Void", "DieDefinitions" })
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
            harmony.Patch(AccessTools.Method(typeof(BattleDiceBehavior), "SaveBeforeRollDiceStateForAchievements"),
                prefix: new HarmonyMethod(typeof(ExtraDiceChecks), nameof(SkipAchievements)));
            ExtraDiceXmlChecks.Run();
            CheckVoid();
            CheckPageIcons(harmony);
        }
        finally { harmony.UnpatchSelf(); }
        Console.WriteLine("PASS Void dice, roll modifiers, die ability suppression and per-copy conversion.");
    }

    // The desktop CLR can exercise the actual color binding without a Unity canvas.
    private sealed class Icon : Image
    {
        public override Color color { get; set; }
    }

    private static readonly List<DiceBehaviour> boundDice = new List<DiceBehaviour>();
    private static void RecordIcon(Image image, DiceBehaviour die, Graphic range) => boundDice.Add(die);
    private static IEnumerable<CodeInstruction> SkipDrawing(IEnumerable<CodeInstruction> source) =>
        source.MethodReplacer(AccessTools.Method(typeof(DiceUtilities).Assembly.GetType("BEPKeywordSet.Retained_DiePresentation"), "SetIcon"),
            AccessTools.Method(typeof(ExtraDiceChecks), nameof(RecordIcon)));

    private static void CheckPageIcons(Harmony harmony)
    {
        var assembly = typeof(DiceUtilities).Assembly;
        var presentation = assembly.GetType("BEPKeywordSet.Retained_DiePresentation", true);
        var bind = AccessTools.Method(presentation, "SetIcons");
        harmony.Patch(bind, transpiler: new HarmonyMethod(typeof(ExtraDiceChecks), nameof(SkipDrawing)));
        var first = new DiceBehaviour();
        var second = new DiceBehaviour();
        var icons = new Image[3];
        foreach (var dice in new[] { new List<DiceBehaviour> { first, second }, new List<DiceBehaviour> { first }, null })
        {
            boundDice.Clear();
            bind.Invoke(null, new object[] { icons, dice });
            Program.Require(boundDice.Count == icons.Length &&
                boundDice[0] == dice?.FirstOrDefault() && boundDice[1] == dice?.ElementAtOrDefault(1) && boundDice[2] == null,
                "An empty or shorter page left a previous die on a hidden icon.");
        }

        var type = assembly.GetType("BEPKeywordSet.PageDieTint", true);
        var apply = AccessTools.Method(type, "Apply");
        var restore = AccessTools.Method(type, "Restore");
        var source = FormatterServices.GetUninitializedObject(type);
        var icon = (Icon)FormatterServices.GetUninitializedObject(typeof(Icon));
        var original = new Color(.85f, .9f, .95f, .6f);
        icon.color = original;
        apply.Invoke(source, new object[] { icon, Color.green });

        // Instantiate copies serialized fields and the Image color, but no external table entries.
        var copy = FormatterServices.GetUninitializedObject(type);
        foreach (var field in AccessTools.GetDeclaredFields(type).Where(f => f.IsDefined(typeof(SerializeField), false)))
            field.SetValue(copy, field.GetValue(source));
        var clonedIcon = (Icon)FormatterServices.GetUninitializedObject(typeof(Icon));
        clonedIcon.color = icon.color;
        restore.Invoke(copy, new object[] { clonedIcon });
        Program.Require(clonedIcon.color == original && icon.color == new Color(0, 1, 0, .6f),
            "A cloned page inherited a tint or reset the source page.");
        apply.Invoke(source, new object[] { icon, Color.yellow });
        icon.color = new Color(1, 1, 0, .4f);
        restore.Invoke(source, new object[] { icon });
        original.a = .4f;
        Program.Require(icon.color == original, "Changing special dice lost the original icon color or current alpha.");
        Console.WriteLine("PASS cloned, reused and hidden page die icons.");
    }

    private static IEnumerable<CodeInstruction> SkipAnimation(IEnumerable<CodeInstruction> source) =>
        source.MethodReplacer(AccessTools.Method(typeof(DiceUtilities).Assembly.GetType("BEPKeywordSet.DieChange_Presentation"), "Play"),
            AccessTools.Method(typeof(ExtraDiceChecks), nameof(NoAnimation)));

    private static void NoAnimation(BattlePlayingCardDataInUnitModel page, int index, List<DiceBehaviour> destination) { }

    private static bool SkipAchievements() => false;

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
