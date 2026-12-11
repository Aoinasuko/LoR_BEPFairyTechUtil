using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class ExtendedHand_Battle
    {
        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.AddCardToHand))]
        private static class Patch_Draw
        {
            private static void Postfix(BattleUnitModel ____self, BattleDiceCardModel card, bool __runOriginal)
            {
                if (__runOriginal) ExtendedHand_Runtime.AfterAddToHand(____self, card);
            }
        }

        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.UseCard))]
        private static class Patch_Assigned
        {
            private static void Postfix(BattleUnitModel ____self, BattleDiceCardModel card, bool __runOriginal)
            {
                if (__runOriginal) ExtendedHand_Runtime.Assigned(____self, card);
            }
        }

        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.SpendCard))]
        private static class Patch_Spent
        {
            private static void Postfix(BattleUnitModel ____self, BattleDiceCardModel card, bool __result)
            {
                if (__result) ExtendedHand_Runtime.Spent(____self, card);
            }
        }

        // Counter dice can commit Light before the page's actual On Use. Kept dice
        // may replay that action later, so consume the original hand only once.
        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnUseCard))]
        private static class Patch_Use
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattlePlayingCardDataInUnitModel __instance, bool __runOriginal)
            {
                if (__runOriginal && !__instance.isKeepedCard)
                    ExtendedHand_Runtime.NotifyUse(__instance.owner, __instance.card);
            }
        }

        // Instant pages have no playing action. Native AddCard commits their cost
        // immediately before resolving their instant ability.
        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.SpendCardAndCost))]
        private static class Patch_UseInstant
        {
            private static void Postfix(BattleUnitModel __instance, BattleDiceCardModel card, bool __runOriginal)
            {
                if (__runOriginal && card?.GetSpec()?.Ranged == CardRange.Instance)
                    ExtendedHand_Runtime.NotifyUse(__instance, card);
            }
        }

        // Explicit cancellation refunds Light in ReturnCardToHand. Unplayed reservations
        // can also return in bulk when Ruina finalizes the Scene.
        [HarmonyPatch]
        private static class Patch_ReturnReservations
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.ReturnCardToHand));
                yield return AccessTools.DeclaredMethod(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.DiscardCardsInUse));
            }
            private static void Postfix(BattleUnitModel ____self) => ExtendedHand_Runtime.RestoreCanceled(____self);
        }

        [HarmonyPatch]
        private static class Patch_Availability
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattleUnitModel), nameof(BattleUnitModel.CheckCardAvailable));
                yield return AccessTools.DeclaredMethod(typeof(BattleUnitModel), nameof(BattleUnitModel.CheckCardAvailableForPlayer));
                yield return AccessTools.DeclaredMethod(typeof(BattleUnitModel), nameof(BattleUnitModel.IsCardChoosable));
            }
            private static bool Prefix(BattleUnitModel __instance, BattleDiceCardModel card) =>
                ExtendedHand_Runtime.CanPlay(__instance, card);
        }

        [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.GetClickableState))]
        private static class Patch_Clickable
        {
            private static bool Prefix(BattleDiceCardUI __instance, ref BattleDiceCardUI.ClickableState __result)
            {
                if (ExtendedHand_Runtime.CanPlay(null, __instance.CardModel)) return true;
                __result = BattleDiceCardUI.ClickableState.CannotClick;
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.OnClick))]
        private static class Patch_Click
        {
            private static bool Prefix(BattleDiceCardUI __instance) => ExtendedHand_Runtime.CanPlay(null, __instance.CardModel);
        }

        [HarmonyPatch(typeof(BattleUnitCardsInHandUI), nameof(BattleUnitCardsInHandUI.ApplySelectedCard))]
        private static class Patch_ApplySelection
        {
            private static bool Prefix(BattleUnitCardsInHandUI __instance) =>
                ExtendedHand_Runtime.CanPlay(__instance.SelectedModel, __instance.GetSelectedCard()?.CardModel);
        }

        [HarmonyPatch]
        private static class Patch_Assign
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.AddCard));
                yield return AccessTools.DeclaredMethod(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.OnApplyCard));
            }
            private static bool Prefix(BattleUnitModel ____self, BattleDiceCardModel card) => ExtendedHand_Runtime.CanPlay(____self, card);
        }

        [HarmonyPatch]
        private static class Patch_BattleReset
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(StageController), "InitCommon");
                yield return AccessTools.DeclaredMethod(typeof(StageController), nameof(StageController.ClearBattle));
                yield return AccessTools.DeclaredMethod(typeof(StageController), nameof(StageController.ClearResources));
                yield return AccessTools.DeclaredMethod(typeof(StageController), nameof(StageController.EndBattle));
            }
            private static void Prefix() => ExtendedHand_Runtime.Reset();
        }
    }
}
