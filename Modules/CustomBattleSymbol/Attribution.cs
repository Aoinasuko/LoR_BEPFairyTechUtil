using System.Collections.Generic;
using System.Reflection;
using BEPFTU.Base;
using HarmonyLib;
using UI;

namespace BEPFTU.CustomBattleSymbol
{
    internal static class Attribution
    {
        internal static void Install() => BattleSymbolServices.SymbolBonus = Bonus;

        private static int Points(GiftModel gift) => Catalog.Find(gift)?.PassiveCost ?? 0;

        private static int Bonus(BookModel book)
        {
            var gifts = (book?.owner ?? book?.basicBookOwner)?.giftInventory;
            int total = 0;
            if (gifts != null)
                foreach (var gift in gifts.GetEquippedList()) total += Points(gift);
            return total;
        }

        // The game uses this method for its label, selection checks and post-load
        // validation. Default Key Pages keep their librarian even while inactive.
        [HarmonyPatch(typeof(BookModel), nameof(BookModel.GetMaxPassiveCost))]
        private static class NativeLimit
        {
            private static void Postfix(BookModel __instance, ref int __result) => __result += Bonus(__instance);
        }

        // Test the two budgets separately. A +2 gift provides two points to each,
        // and removing it must leave both sets of assigned passives affordable.
        private static bool Fits(BookModel book, int remaining)
        {
            if (book == null) return true;
            int normalLimit = book.GetMaxPassiveCost() - Bonus(book) + remaining;
            return book.GetCurrentPassiveCost(origin: true) <= normalLimit &&
                (BattleSymbolServices.ExtendedBonusRequired?.Invoke(book) ?? 0) <= remaining;
        }

        // Native Equip replaces the symbol in the same position without calling
        // UnEquip. Evaluate the final lineup before changing either list.
        private static bool CanChange(UnitDataModel unit, GiftPosition? part, GiftModel replacement)
        {
            if (unit?.giftInventory == null || Persistence.Restoring) return true;
            int previous = 0, remaining = Points(replacement);
            foreach (var gift in unit.giftInventory.GetEquippedList())
            {
                int value = Points(gift);
                previous += value;
                if (part.HasValue && gift.ClassInfo.Position != part.Value) remaining += value;
            }
            return remaining >= previous || Fits(unit.bookItem, remaining) &&
                (unit.bookItem == unit.defaultBook || Fits(unit.defaultBook, remaining));
        }

        internal static bool CanChangeBook(UnitDataModel unit, BookModel next)
        {
            if (unit == null || Persistence.Restoring) return true;
            var worn = unit.bookItem;
            if (worn == null || worn == unit.defaultBook || worn == next || Bonus(worn) == 0) return true;
            // A detachable Key Page loses its wearer's bonus on removal. Do not
            // strand excess passives in inventory, where the next load strips them.
            return Fits(worn, 0);
        }

        [HarmonyPatch(typeof(GiftInventory), nameof(GiftInventory.Equip))]
        private static class Equip
        {
            private static bool Prefix(UnitDataModel ____owner, GiftModel gift) =>
                gift?.ClassInfo == null || CanChange(____owner, gift.ClassInfo.Position, gift);
        }

        [HarmonyPatch(typeof(GiftInventory), nameof(GiftInventory.UnEquip))]
        private static class Remove
        {
            private static bool Prefix(UnitDataModel ____owner, GiftModel gift) =>
                gift?.ClassInfo == null || CanChange(____owner, gift.ClassInfo.Position, null);
        }

        [HarmonyPatch(typeof(GiftInventory), nameof(GiftInventory.UnEquipAll))]
        private static class RemoveAll
        {
            private static bool Prefix(UnitDataModel ____owner) => CanChange(____owner, null, null);
        }

        // Formation presets also use this command. Leave scripted story removals
        // and unit initialization to the game's lower-level EquipBook method.
        [HarmonyPatch(typeof(UnitDataModel), nameof(UnitDataModel.EquipBookForUI))]
        private static class ChangeBook
        {
            private static bool Prefix(UnitDataModel __instance, BookModel newBook) => CanChangeBook(__instance, newBook);
        }

        // Also veto the original UI operation before the game awards equipment
        // achievements, changes the portrait or updates the quest counters.
        private static bool Warn()
        {
            UIAlarmPopup.instance.SetAlarmText(TextDataModel.CurrentLanguage == "jp"
                ? "変更するとパッシブの帰属コストが上限を超えます。\n通常帰属・拡張帰属のコストを先に減らしてください。"
                : "This change would exceed the attribution limit.\nReduce the cost of normal or extended passives first.");
            return false;
        }

        [HarmonyPatch(typeof(UIGiftInventory), nameof(UIGiftInventory.OnClickGiftSlot))]
        private static class ChooseGift
        {
            private static bool Prefix(UnitDataModel ____currentUnit, UIGiftInvenSlot slot) =>
                slot?.giftData?.ClassInfo == null || CanChange(____currentUnit, slot.giftData.ClassInfo.Position, slot.giftData) || Warn();
        }

        [HarmonyPatch(typeof(UIGiftInventory), nameof(UIGiftInventory.OnClickUnequip))]
        private static class RemoveGift
        {
            private static bool Prefix(UnitDataModel ____currentUnit, GiftPosition ____currentPart) =>
                CanChange(____currentUnit, ____currentPart, null) || Warn();
        }

        [HarmonyPatch]
        private static class ChoosePage
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var type in new[] { typeof(UIInvenEquipPageSlot), typeof(UIInvenLeftEquipPageSlot),
                    typeof(UISettingInvenEquipPageSlot), typeof(UISettingInvenEquipPageLeftSlot) })
                    yield return AccessTools.DeclaredMethod(type, nameof(UIInvenEquipPageSlot.OnClickEquipButton));
            }

            private static bool Prefix(UIOriginEquipPageSlot __instance)
            {
                var book = __instance.BookDataModel;
                return book == null || CanChangeBook(book.owner ?? UI.UIController.Instance.CurrentUnit,
                    book.owner == null ? book : null) || Warn();
            }
        }

        [HarmonyPatch]
        private static class ReleasePage
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UILibrarianInfoInCardPhase), nameof(UILibrarianInfoInCardPhase.OnClickReleaseToggle));
                yield return AccessTools.Method(typeof(UIBattleSettingLibrarianInfoPanel), nameof(UIBattleSettingLibrarianInfoPanel.OnClickReleaseToggle));
            }

            private static bool Prefix(object __instance, UnitDataModel ___unitdata)
            {
                if (CanChangeBook(___unitdata, null)) return true;
                // Unity toggles the control before invoking the callback.
                if (__instance is UILibrarianInfoInCardPhase library) library.SetReleaseToggle();
                if (__instance is UIBattleSettingLibrarianInfoPanel preparation) preparation.SetReleaseToggle();
                return Warn();
            }
        }
    }
}
