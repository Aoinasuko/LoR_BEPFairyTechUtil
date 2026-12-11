using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BEPKeywordSet
{
    // The game dispatches OnRoundStart, OnUseOtherCard_inHand, and the other card
    // events by walking its ordinary piles. Extend only these dispatch snapshots:
    // draws, hand-size checks, random discards and the waiting list remain separate.
    [HarmonyPatch]
    internal static class ExtendedHand_SceneEvents
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var name in new[] { nameof(BattleAllyCardDetail.OnRoundStart), nameof(BattleAllyCardDetail.OnRoundEnd_before),
                nameof(BattleAllyCardDetail.OnRoundEnd), nameof(BattleAllyCardDetail.OnDrawCard), nameof(BattleAllyCardDetail.OnUseCard),
                nameof(BattleAllyCardDetail.OnBreakState), nameof(BattleAllyCardDetail.OnWinParrying), nameof(BattleAllyCardDetail.OnLoseParrying) })
                yield return AccessTools.DeclaredMethod(typeof(BattleAllyCardDetail), name);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var all = AccessTools.DeclaredMethod(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.GetAllDeck));
            var hand = AccessTools.DeclaredField(typeof(BattleAllyCardDetail), "_cardInHand");
            var owner = AccessTools.DeclaredField(typeof(BattleAllyCardDetail), "_self");
            var extend = AccessTools.DeclaredMethod(typeof(ExtendedHand_Runtime), nameof(ExtendedHand_Runtime.CardsForEvents));
            // OnRoundEnd also accesses the live hand to remove temporary pages.
            bool handDispatch = __originalMethod.Name != nameof(BattleAllyCardDetail.OnRoundEnd);
            foreach (var code in instructions)
            {
                yield return code;
                if (!code.Calls(all) && !(handDispatch && code.LoadsField(hand))) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld, owner);
                yield return new CodeInstruction(OpCodes.Call, extend);
            }
        }

        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.OnRoundEnd))]
        private static class Patch_TemporaryPages
        {
            private static void Prefix(BattleUnitModel ____self, bool __runOriginal)
            {
                if (__runOriginal) ExtendedHand_Scripts.ForEach(____self, hand => hand.OnRoundEnd(), nameof(BEPExtraHand_Base.OnRoundEnd));
            }

            private static void Postfix(BattleUnitModel ____self, bool __runOriginal)
            {
                if (__runOriginal) ExtendedHand_Runtime.CleanUp(____self, temporaryOnly: true);
            }
        }

        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.OnRoundStart))]
        private static class Patch_RoundStart
        {
            private static void Prefix(BattleUnitModel ____self, bool __runOriginal)
            {
                // After the owner's buffs, before native in-hand page scripts.
                if (__runOriginal) ExtendedHand_Scripts.ForEach(____self, hand => hand.OnRoundStart(), nameof(BEPExtraHand_Base.OnRoundStart));
            }
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnStartBattle))]
        private static class Patch_CombatStart
        {
            private static void Postfix(BattleUnitModel __instance, bool __runOriginal)
            {
                if (__runOriginal) ExtendedHand_Scripts.ForEach(__instance, hand => hand.OnStartBattle(), nameof(BEPExtraHand_Base.OnStartBattle));
            }
        }

        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.DiscardCardsInUse))]
        private static class Patch_ExhaustedPages
        {
            private static void Postfix(BattleUnitModel ____self, bool __runOriginal)
            {
                if (__runOriginal) ExtendedHand_Runtime.CleanUp(____self, temporaryOnly: false);
            }
        }
    }
}
