using System.Collections.Generic;
using System.Reflection;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPKeywordSet
{
    // Let Ruina resolve an explicitly named copy using its own shuffle, discard and
    // exhaust rules. Random choices and bulk operations still read only the normal hand.
    internal static class ExtendedHand_TargetedMoves
    {
        private static bool CustomPage(BattleUnitModel owner, BattleDiceCardModel page)
        {
            var id = ExtendedHand_Runtime.GetHandId(owner, page);
            return id != null && id != ExtendedHand_Catalog.RecollectionId;
        }

        private static bool Lend(BattleUnitModel owner, BattleDiceCardModel page)
        {
            if (!CustomPage(owner, page)) return false;
            var ordinary = DeckExtension.Hand(owner.allyCardDetail);
            if (ordinary.Contains(page)) return false;
            ordinary.Add(page);
            return true;
        }

        [HarmonyPatch]
        private static class Patch_OnePage
        {
            private enum Source { None, Hand, Reserved }
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var type = typeof(BattleAllyCardDetail);
                yield return AccessTools.DeclaredMethod(type, nameof(BattleAllyCardDetail.ExhaustACard));
                yield return AccessTools.DeclaredMethod(type, nameof(BattleAllyCardDetail.ExhaustACardAnywhere));
                yield return AccessTools.DeclaredMethod(type, nameof(BattleAllyCardDetail.ExhaustCardInHand), new[] { typeof(BattleDiceCardModel) });
                yield return AccessTools.DeclaredMethod(type, nameof(BattleAllyCardDetail.ReturnCardInHandToDeck));
            }

            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleUnitModel ____self, BattleDiceCardModel card, bool __runOriginal, out Source __state)
            {
                __state = Source.None;
                if (!__runOriginal) return;
                if (Lend(____self, card)) __state = Source.Hand;
                else if (ExtendedHand_Runtime.IsAssigned(____self, card) && DeckExtension.Reserved(____self.allyCardDetail).Contains(card))
                    __state = Source.Reserved;
            }

            private static void Finalizer(BattleUnitModel ____self, BattleDiceCardModel card, Source __state)
            {
                if (__state == Source.Reserved)
                {
                    if (ExtendedHand_Runtime.IsAssigned(____self, card) && !DeckExtension.Reserved(____self.allyCardDetail).Contains(card))
                        ExtendedHand_Runtime.Remove(____self, card);
                    return;
                }
                if (__state != Source.Hand || !CustomPage(____self, card)) return;
                // If still present, a passive or another mod vetoed the move.
                if (!DeckExtension.Hand(____self.allyCardDetail).Remove(card))
                    ExtendedHand_Runtime.Remove(____self, card);
            }
        }

        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.DiscardACardByAbility), typeof(List<BattleDiceCardModel>))]
        private static class Patch_Discard
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleUnitModel ____self, List<BattleDiceCardModel> cardList, bool __runOriginal,
                out List<BattleDiceCardModel> __state)
            {
                __state = null;
                if (!__runOriginal) return;
                foreach (var page in cardList)
                {
                    if (!Lend(____self, page)) continue;
                    if (__state == null) __state = new List<BattleDiceCardModel>();
                    __state.Add(page);
                }
            }

            private static void Finalizer(BattleUnitModel ____self, List<BattleDiceCardModel> __state)
            {
                if (__state == null) return;
                foreach (var page in __state)
                {
                    if (!CustomPage(____self, page)) continue;
                    var deck = ____self.allyCardDetail;
                    if (DeckExtension.Discard(deck).Contains(page)) ExtendedHand_Runtime.Remove(____self, page);
                    else DeckExtension.Hand(deck).Remove(page);
                }
            }
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnDiscardByAbility))]
        private static class Patch_CommittedDiscard
        {
            // The native transfer is complete here; discard listeners may redraw this very
            // copy. Incineration's higher-priority receipt has already recorded a manual burn.
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleUnitModel __instance, List<BattleDiceCardModel> cards)
            {
                var discard = DeckExtension.Discard(__instance.allyCardDetail);
                foreach (var page in cards.ToArray())
                    if (CustomPage(__instance, page) && discard.Contains(page)) ExtendedHand_Runtime.Remove(__instance, page);
            }
        }

        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.AddCardToDeck))]
        private static class Patch_AddToDeck
        {
            private static void Postfix(BattleUnitModel ____self, List<BattleDiceCardModel> cards, bool __runOriginal)
            {
                if (!__runOriginal) return;
                var deck = DeckExtension.Deck(____self.allyCardDetail);
                foreach (var page in cards.ToArray())
                {
                    var id = ExtendedHand_Runtime.GetHandId(____self, page);
                    if (id == null || !deck.Contains(page)) continue;
                    if (id == ExtendedHand_Catalog.RecollectionId)
                    {
                        page.exhaust = page.temporary;
                        page.costSpended = false;
                        BattleFeatureHooks.ForgetWaiting?.Invoke(____self, page);
                    }
                    else ExtendedHand_Runtime.Remove(____self, page);
                }
            }
        }
    }
}
