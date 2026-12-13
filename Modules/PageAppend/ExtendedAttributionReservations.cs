using System.Collections.Generic;
using HarmonyLib;
using UI;

namespace BEPPageAppend
{
    internal static partial class ExtendedAttribution
    {
        // Native attribution and equipment share a key-page instance with the extension,
        // but the extension must never write a normal donor link into the native save.
        [HarmonyPatch(typeof(BookInventoryModel), nameof(BookInventoryModel.GetBookList_PassiveEquip))]
        private static class NormalDonorList
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(ref List<BookModel> __result)
            {
                if (HasData) __result = __result.FindAll(b => !Assigned.ContainsKey(b) && Recipient(b) == null);
            }
        }

        [HarmonyPatch(typeof(BookModel), nameof(BookModel.EquipGivePassiveBook))]
        private static class NormalDonorValidation
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(BookModel __instance, BookModel book) => !HasData ||
                (Recipient(__instance) == null && Recipient(book) == null && !Assigned.ContainsKey(book));
        }

        [HarmonyPatch(typeof(BookModel), nameof(BookModel.CanSuccessionPassive))]
        private static class CheckOrdinaryPassive
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookModel __instance, PassiveModel targetpassive, ref GivePassiveState haspassiveState, ref bool __result)
            {
                if (!__result || !Assigned.TryGetValue(__instance, out var draft)) return;
                foreach (var existing in draft.Passives)
                    if (AttributionDraft.Conflicts(existing, targetpassive.originpassive))
                    {
                        haspassiveState = GivePassiveState.Lock;
                        __result = false;
                        break;
                    }
            }
        }

        [HarmonyPatch(typeof(BookModel), nameof(BookModel.ChangePassive))]
        private static class ApplyOrdinaryPassive
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(BookModel __instance, PassiveModel changeBookPassive)
            {
                if (!Assigned.TryGetValue(__instance, out var draft)) return true;
                foreach (var existing in draft.Passives)
                    if (AttributionDraft.Conflicts(existing, changeBookPassive.originpassive)) return false;
                return true;
            }
        }

        [HarmonyPatch(typeof(BookInventoryModel), nameof(BookInventoryModel.GetBookList_equipWithOutEquipedBook))]
        private static class EquipList
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(ref List<BookModel> __result)
            {
                if (HasData) __result = __result.FindAll(b => Recipient(b) == null);
            }
        }

        [HarmonyPatch(typeof(BookModel), nameof(BookModel.CanEquipBookByGivePassive))]
        private static class EquipValidation
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookModel __instance, ref bool __result)
            {
                if (__result && HasData && Recipient(__instance) != null) __result = false;
            }
        }

        [HarmonyPatch(typeof(UnitDataModel), nameof(UnitDataModel.EquipBook))]
        private static class EquipReservedBook
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(BookModel newBook) => !HasData || Recipient(newBook) == null;
        }

        [HarmonyPatch(typeof(BookModel), nameof(BookModel.GetPassiveBookState))]
        private static class DonorStatus
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookModel __instance, ref UIPassiveBookEquipType __result)
            {
                if (HasData && Recipient(__instance) != null) __result = UIPassiveBookEquipType.Give;
            }
        }

        [HarmonyPatch(typeof(BookModel), nameof(BookModel.GetGiveBookModel))]
        private static class DonorRecipient
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookModel __instance, ref BookModel __result)
            {
                if (__result == null && HasData) __result = Recipient(__instance);
            }
        }

        [HarmonyPatch(typeof(BookModel), nameof(BookModel.ReleasePassiveAll))]
        private static class ReleaseNativeLinks
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(BookModel __instance) => !HasData || Recipient(__instance) == null;
        }

        [HarmonyPatch(typeof(BookInventoryModel), nameof(BookInventoryModel.RemoveBook))]
        private static class RemoveBook
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookModel book, bool __result) { if (__result) Forget(book); }
        }

        [HarmonyPatch(typeof(BookInventoryModel), nameof(BookInventoryModel.RemoveBookByFeed))]
        private static class FeedBook
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookModel book) { if (HasData && !book.IsBasicBook()) Forget(book); }
        }
    }
}
