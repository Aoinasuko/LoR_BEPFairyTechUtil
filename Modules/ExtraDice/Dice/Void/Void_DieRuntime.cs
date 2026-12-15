using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace BEPKeywordSet
{
    public sealed class BEPExtraDice_Void : BEPExtraDice_Base
    {
        internal static void ClearAbilities(BattleDiceBehavior die)
        {
            // Ranged clashes can share an ability list with an earlier die. Detach
            // this die without clearing its source or invalidating a running callback.
            die.abilityList = new List<DiceCardAbilityBase>();
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.AddAbility))]
        private static class Patch_AddAbility
        {
            private static bool Prefix(BattleDiceBehavior __instance) =>
                !Void_Die.IsVoid(__instance.behaviourInCard);
        }

        [HarmonyPatch]
        private static class Patch_DieAbilities
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.OnEventDiceAbility));
                yield return AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GiveDamage));
                yield return AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.OnEndFarAreaBehaviourAtk));
                yield return AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.DestroyDice));
                yield return AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.UpdateDiceFinalValue));
            }

            // A script can write the public list directly. Keep the native methods
            // running so they still dispatch page, passive and status callbacks.
            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleDiceBehavior __instance)
            {
                if (__instance.abilityList?.Count != 0 && Void_Die.IsVoid(__instance.behaviourInCard))
                    ClearAbilities(__instance);
            }
        }

        [HarmonyPatch]
        private static class Patch_Range
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GetDiceMin));
                yield return AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GetDiceMax));
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleDiceBehavior __instance, ref int __result)
            {
                if (__result != 1 && Void_Die.IsVoid(__instance.behaviourInCard)) __result = 1;
            }
        }

        [HarmonyPatch]
        private static class Patch_RawRoll
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleUnitPassiveDetail), nameof(BattleUnitPassiveDetail.ChangeDiceResult));
                yield return AccessTools.Method(typeof(BattleUnitEmotionDetail), nameof(BattleUnitEmotionDetail.ChangeDiceResult));
                yield return AccessTools.Method(typeof(BattleUnitBufListDetail), nameof(BattleUnitBufListDetail.ChangeDiceResult));
            }

            // RollDice passes its raw field by reference to these three groups in
            // order. Restore it before the next group and the page's OnRollDice.
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleDiceBehavior behavior, ref int diceResult)
            {
                if (diceResult != 1 && Void_Die.IsVoid(behavior?.behaviourInCard)) diceResult = 1;
            }
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.UpdateDiceFinalValue))]
        private static class Patch_FinalRoll
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleDiceBehavior __instance, ref int ____diceResultValue, ref int ____diceFinalResultValue)
            {
                if ((____diceResultValue != 1 || ____diceFinalResultValue != 1) && Void_Die.IsVoid(__instance.behaviourInCard))
                    ____diceResultValue = ____diceFinalResultValue = 1;
            }
        }
    }
}
