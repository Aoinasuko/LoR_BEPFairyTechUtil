using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class Coin_Runtime
    {
        private sealed class PageRoll
        {
            internal BattleDiceBehavior Last;
            internal int BaseValue;
            internal int RolledValue;
            internal bool AwaitingRoll;
            internal bool RolledCoin;
        }

        private static readonly ConditionalWeakTable<BattlePlayingCardDataInUnitModel, PageRoll> Pages =
            new ConditionalWeakTable<BattlePlayingCardDataInUnitModel, PageRoll>();
        private static readonly ConditionalWeakTable<BattleDiceBehavior, Coin_Event> Tosses =
            new ConditionalWeakTable<BattleDiceBehavior, Coin_Event>();
        private static readonly AccessTools.FieldRef<BattlePlayingCardDataInUnitModel, List<int>> ExcludedDice =
            AccessTools.FieldRefAccess<BattlePlayingCardDataInUnitModel, List<int>>("_excludedIndies");
        [ThreadStatic] private static BattleDiceBehavior changingResult;

        internal static bool TryGetEvent(BattleDiceBehavior die, out Coin_Event result)
        {
            result = null;
            return die != null && Tosses.TryGetValue(die, out result);
        }

        internal static bool TryGetResult(BattleDiceBehavior die, out bool heads, out int delta)
        {
            if (TryGetEvent(die, out var toss))
            {
                heads = toss.Heads;
                delta = toss.Delta;
                return true;
            }
            heads = false;
            delta = 0;
            return false;
        }

        internal static int HeadsChance(BattleUnitEmotionDetail emotion)
        {
            int difference = 0;
            var coins = emotion?.AllEmotionCoins;
            if (coins != null)
                for (int i = 0; i < coins.Count; i++)
                    difference += coins[i].CoinType == EmotionCoinType.Positive ? 1 : -1;
            return 50 + 4 * Math.Max(-10, Math.Min(10, difference));
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnStartCardAction))]
        private static class Patch_Start
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel curCard)
            {
                // Repeated pages, kept dice and mass-attack victims can reuse an action object.
                if (curCard == null) return;
                Coin_Scene.Begin(curCard);
                Pages.Remove(curCard);
                foreach (var die in curCard.cardBehaviorQueue) Tosses.Remove(die);
                if (curCard.currentBehavior != null) Tosses.Remove(curCard.currentBehavior);
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.NextDice))]
        private static class Patch_Next
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel __instance)
            {
                if (!Pages.TryGetValue(__instance, out var page)) return;
                // NextDice skips destroyed entries inside its dequeue loop. It also advances
                // over unrolled defense dice in one-sided combat.
                var queue = __instance.cardBehaviorQueue;
                if (page.AwaitingRoll || page.Last != __instance.currentBehavior ||
                    (queue.Count > 0 && queue.Peek().DiceDestroyed))
                    page.Last = null;
                page.AwaitingRoll = true;
            }

            private static void Postfix(BattlePlayingCardDataInUnitModel __instance)
            {
                var selected = __instance.currentBehaviorUI;
                if (selected != null) Tosses.Remove(selected);
            }
        }

        [HarmonyPatch(typeof(BattleFarAreaPlayManager), "RollVictimsDice")]
        private static class Patch_AreaDefense
        {
            private static void Prefix(BattleFarAreaPlayManager.VictimInfo v, CardRange range)
            {
                var card = v.playingCard;
                if (card == null) return;
                // Summation rolls the whole page from the beginning for every incoming die.
                // Individual mass attacks record destruction by index and apply it after the fight.
                if (range == CardRange.FarArea || (card.currentBehavior != null &&
                    v.destroyedDicesIndex.Contains(card.currentBehavior.Index)))
                    Pages.Remove(card);
            }
        }

        private static int PreviousValue(PageRoll page, BattleDiceBehavior die)
        {
            var previous = page.Last;
            if (previous == null || previous.card != die.card || !previous.CheckUsedBehaviourState()) return 0;
            // A rebuilt page physically omits slots already destroyed by a mass attack.
            if (die.Index > 0 && previous.Index < die.Index - 1 && ExcludedDice(die.card).Contains(die.Index - 1))
                return 0;
            // Only the value passed on has a floor. The current roll still applies
            // power to its full signed value before the game's final clamp.
            return Math.Max(0, page.RolledValue);
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.RollDice))]
        private static class Patch_Roll
        {
            private static bool Prefix(BattleDiceBehavior __instance, ref int ____diceResultValue)
            {
                var action = __instance.card;
                if (action == null) return true;
                // A prediction mod can roll an unattached copy against the live page.
                // Its result must not replace the predecessor of the next actual die.
                var page = Coin_Scene.IsLivePage(action) && !Coin_Scene.IsLiveDie(__instance)
                    ? new PageRoll() : Pages.GetOrCreateValue(action);
                var coin = DieDefinitions.Find<BEPExtraDice_Coin>(__instance.behaviourInCard);
                // A bonus roll (including evasion) stays in its slot without NextDice.
                // Only advancing to another slot replaces that slot's predecessor.
                if (coin != null && Coin_PageOverrides.TryStartCoin(__instance, !page.RolledCoin, out int basis))
                    page.BaseValue = basis;
                else if (page.Last != __instance || page.AwaitingRoll)
                    page.BaseValue = coin != null ? PreviousValue(page, __instance) : 0;
                page.Last = __instance;
                page.RolledValue = 0;
                page.AwaitingRoll = false;
                if (coin == null) return true;

                page.RolledCoin = true;
                bool heads = RandomUtil.Range(1, 100) <= HeadsChance(__instance.owner.emotionDetail);
                var toss = ((BEPExtraDice_Coin)coin.Definition.Effect).Toss(__instance, heads, coin.Power, page.BaseValue);
                Tosses.Remove(__instance);
                Tosses.Add(__instance, toss);
                page.RolledValue = SaturatingAdd(toss.BaseBeforeBonus, toss.Bonus);
                ____diceResultValue = page.RolledValue;

                // Preserve effects that modify the raw result. While they run, a coin
                // has a single possible face: its current value, including any earlier effect.
                var previous = changingResult;
                changingResult = __instance;
                try
                {
                    var owner = __instance.owner;
                    owner.passiveDetail.ChangeDiceResult(__instance, ref ____diceResultValue);
                    owner.emotionDetail.ChangeDiceResult(__instance, ref ____diceResultValue);
                    owner.bufListDetail.ChangeDiceResult(__instance, ref ____diceResultValue);
                }
                finally { changingResult = previous; }

                action.OnRollDice(__instance);
                __instance.OnEventDiceAbility(DiceCardAbilityBase.DiceCardPassiveType.RollDice);
                __instance.isUsed = true;
                return false;
            }

            private static int RememberNumericRoll(int value, BattleDiceBehavior die)
            {
                var card = die.card;
                if (card != null && Pages.TryGetValue(card, out var page) && page.Last == die &&
                    (!Coin_Scene.IsLivePage(card) || Coin_Scene.IsLiveDie(die)))
                    page.RolledValue = value;
                return value;
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                // The numeric roll uses the game's actual min/max and RNG. Capture its face
                // before passive, emotion and status callbacks can change the raw result.
                var roll = AccessTools.Method(typeof(DiceStatCalculator), nameof(DiceStatCalculator.MakeDiceResult));
                var remember = AccessTools.Method(typeof(Patch_Roll), nameof(RememberNumericRoll));
                foreach (var instruction in instructions)
                {
                    yield return instruction;
                    if (instruction.Calls(roll))
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Call, remember);
                    }
                }
            }
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GetDiceMin))]
        private static class Patch_Min
        {
            private static void Postfix(BattleDiceBehavior __instance, ref int __result)
            {
                if (__instance == changingResult) __result = __instance.DiceVanillaValue;
                else if (Coin_Die.IsCoin(__instance.behaviourInCard))
                    __result = Math.Max(1, __instance.behaviourInCard.Min);
            }
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GetDiceMax))]
        private static class Patch_Max
        {
            private static void Postfix(BattleDiceBehavior __instance, ref int __result)
            {
                if (__instance == changingResult) __result = __instance.DiceVanillaValue;
                else if (Coin_Die.IsCoin(__instance.behaviourInCard))
                    __result = Math.Max(1, __instance.behaviourInCard.Dice);
            }
        }

        [HarmonyPatch]
        private static class Patch_PrintedRange
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GetDiceVanillaMin));
                yield return AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GetDiceVanillaMax));
            }

            private static void Postfix(BattleDiceBehavior __instance, ref int __result)
            {
                if (__instance == changingResult) __result = __instance.DiceVanillaValue;
            }
        }

        // These stock abilities either log a reroll at minimum or pick a face
        // directly from XML. A coin has neither a numeric minimum nor a numeric maximum.
        [HarmonyPatch]
        private static class Patch_NumericRoll
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleUnitBuf_Jaeheon_Alive), nameof(BattleUnitBuf.ChangeDiceResult));
                yield return AccessTools.Method(typeof(PassiveAbility_301011), nameof(PassiveAbilityBase.ChangeDiceResult));
            }

            private static bool Prefix(BattleDiceBehavior behavior) => behavior != changingResult;
        }

        [HarmonyPatch(typeof(PassiveAbility_250027), nameof(PassiveAbilityBase.ChangeDiceResult))]
        private static class Patch_PurpleTearReroll
        {
            private static bool Prefix(BattleDiceBehavior behavior, ref bool ____bRerolled)
            {
                if (behavior != changingResult) return true;
                ____bRerolled = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(PassiveAbility_305111), nameof(PassiveAbilityBase.ChangeDiceResult))]
        private static class Patch_ShyLookFinal
        {
            private static bool Prefix(BattleDiceBehavior behavior, ShyLookTodayFinalMapManager ____map)
            {
                // One boss page explicitly sets zero for the happiest expression.
                return behavior != changingResult || (behavior.card.card.XmlData.id == 9903105 && ____map.Face == 0);
            }
        }

        internal static int SaturatingAdd(int left, int right)
        {
            long sum = (long)left + right;
            return (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, sum));
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.UpdateDiceFinalValue))]
        private static class Patch_Final
        {
            private static int ClampFinal(int floor, int value, BattleDiceBehavior die) =>
                Math.Max(Coin_Die.IsCoin(die.behaviourInCard) ? 0 : floor, value);

            private static int AddPower(int left, int right, BattleDiceBehavior die) =>
                Coin_Die.IsCoin(die.behaviourInCard) ? SaturatingAdd(left, right) : unchecked(left + right);

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var max = AccessTools.Method(typeof(Mathf), nameof(Mathf.Max), new[] { typeof(int), typeof(int) });
                var clamp = AccessTools.Method(typeof(Patch_Final), nameof(ClampFinal));
                var add = AccessTools.Method(typeof(Patch_Final), nameof(AddPower));
                foreach (var instruction in instructions)
                {
                    bool addition = instruction.opcode == OpCodes.Add;
                    if (addition || instruction.Calls(max))
                    {
                        // Retain native power doubling, halving, invalidity and nullification.
                        instruction.opcode = OpCodes.Ldarg_0;
                        instruction.operand = null;
                        yield return instruction;
                        yield return new CodeInstruction(OpCodes.Call, addition ? add : clamp);
                    }
                    else yield return instruction;
                }
            }
        }
    }
}
