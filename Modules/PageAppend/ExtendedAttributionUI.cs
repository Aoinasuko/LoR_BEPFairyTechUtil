using System;
using System.Collections.Generic;
using System.Linq;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;

namespace BEPPageAppend
{
    // Only the native editor's read paths see the draft. Its donor and passive models
    // must never be put in the library's ordinary attribution lists or save records.
    internal static partial class ExtendedAttributionUI
    {
        internal static AttributionDraft Draft { get; private set; }
        private static bool openingChoice;
        private static readonly AccessTools.FieldRef<UIPassiveSuccessionPopup, UIPassiveSuccessionList> PassiveList =
            typeof(UIPassiveSuccessionPopup).FieldRefAccess<UIPassiveSuccessionList>("equipPassiveList");
        private static readonly AccessTools.FieldRef<UIPassiveSuccessionPopup, TextMeshProUGUI> CostLabel =
            typeof(UIPassiveSuccessionPopup).FieldRefAccess<TextMeshProUGUI>("txt_costContent");
        private static readonly AccessTools.FieldRef<UIPassiveSuccessionPopup, TextMeshProUGUI> CostTitle =
            typeof(UIPassiveSuccessionPopup).FieldRefAccess<TextMeshProUGUI>("txt_costTitle");
        private static string previousCostTitle;
        private static string previousCostKey;

        private static bool Choose(BookModel target, Action open)
        {
            if (openingChoice || target == null || !CompositionStore.StoryCleared) return true;
            var draft = ExtendedAttribution.Begin(target);
            if (draft == null) return true;
            AttributionChoice.Show(draft.Limit, normal =>
            {
                Draft = normal ? null : draft;
                openingChoice = true;
                try { open(); }
                finally
                {
                    openingChoice = false;
                    if (!UIPassiveSuccessionPopup.Instance.IsOpened()) End();
                }
            });
            return false;
        }

        private static void End()
        {
            if (previousCostTitle != null && UIPassiveSuccessionPopup.Instance != null)
            {
                var title = CostTitle(UIPassiveSuccessionPopup.Instance);
                title.text = previousCostTitle;
                var loader = title.GetComponent<UITextDataLoader>();
                if (loader != null) { loader.key = previousCostKey; loader.SetText(); }
            }
            L10n.LanguageChanged -= RefreshCostTitle;
            previousCostTitle = null;
            previousCostKey = null;
            Draft = null;
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.SetData))]
        private static class ChooseForUnit
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(UIPassiveSuccessionPopup __instance, UnitDataModel unit, UIPassiveSuccessionPopup.ApplyEvent applyfunc)
            {
                if (unit == null || (LibraryModel.Instance.PlayHistory.Start_TheBlueReverberationPrimaryBattle == 1 &&
                    LibraryModel.Instance.IsClearTheBlueReverberationPrimary(unit.OwnerSephirah))) return true;
                return Choose(unit.bookItem, () => __instance.SetData(unit, applyfunc));
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.SetDataOnly))]
        private static class ChooseForBook
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(UIPassiveSuccessionPopup __instance, BookModel currentbook, UIPassiveSuccessionPopup.ApplyEvent applyfunc)
                => Choose(currentbook, () => __instance.SetDataOnly(currentbook, applyfunc));
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.Close))]
        private static class CloseEditor
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix() => End();
        }

        private static List<BookModel> DisplayDonors(BookModel book, bool origin)
            => Draft != null && book == Draft.Target ? Draft.Donors : book.GetEquipedBookList(origin);

        private static List<BookModel> AvailableDonors(BookInventoryModel inventory, BookModel target)
            => Draft == null ? inventory.GetBookList_PassiveEquip(target) :
                inventory.GetBookList_equip().Where(book => Draft.Donors.Contains(book) || Draft.CanAddDonor(book)).ToList();

        private static bool AvailableInRightList(BookModel book, bool origin)
            => Draft == null ? book.CanToGivePassiveBook(origin) : !Draft.Donors.Contains(book);

        private static List<PassiveModel> DisplayPassives(BookModel target)
        {
            if (Draft == null || Draft.Target != target) return target.GetPassiveModelList();
            var rows = new List<PassiveModel>();
            foreach (var donor in Draft.Donors)
                foreach (var passive in Draft.GetPassives(donor))
                {
                    var row = new PassiveModel(LorId.None, target.instanceId, 1);
                    row.InitReservedData();
                    row.reservedData.currentpassive = passive;
                    row.reservedData.receivepassivebookId = donor.instanceId;
                    rows.Add(row);
                }
            return rows;
        }

        private static bool CanSelectInCenter(BookModel target, PassiveModel passive, out GivePassiveState state)
        {
            if (Draft == null) return target.CanSuccessionPassive(passive, out state);
            var donor = Draft.Donors.Find(b => b.instanceId == passive.BookInstanceId);
            var id = passive.originpassive.id;
            if (donor == null) state = GivePassiveState.Lock;
            else if (Draft.IsSelected(donor, id)) state = GivePassiveState.Using;
            else if (!Draft.CanSelect(donor, id)) state = GivePassiveState.Lock;
            else state = GivePassiveState.None;
            return state == GivePassiveState.None;
        }

        private static void Refresh(bool donorsChanged)
        {
            var popup = UIPassiveSuccessionPopup.Instance;
            popup.SetLeftEquipBooks();
            var left = PassiveList(popup);
            var rows = DisplayPassives(Draft.Target);
            left.SetEquipModelData(rows);
            foreach (var slot in left.slotlist) slot.SetOffNormalSlotInAnim();
            popup.centerBookListPanel.SetBooksData(Draft.Donors);
            foreach (var book in Draft.Donors)
                popup.centerBookListPanel.GetBookSlot(book)?.SetOffNormalSlotInAnim();
            if (donorsChanged)
                popup.rightBookListPanel.SetPassiveBooksData(AvailableDonors(Singleton<BookInventoryModel>.Instance, Draft.Target));
            ShowCost(popup);
        }

        private static void ShowCost(UIPassiveSuccessionPopup popup)
        {
            var title = CostTitle(popup);
            if (previousCostTitle == null)
            {
                previousCostTitle = title.text;
                var loader = title.GetComponent<UITextDataLoader>();
                previousCostKey = loader?.key;
                if (loader != null) loader.key = "";
                L10n.LanguageChanged += RefreshCostTitle;
            }
            title.text = L10n.Get("AttrExtended");
            CostLabel(popup).text = Draft.Cost + " / " + Draft.Limit;
        }

        private static void RefreshCostTitle()
        {
            if (Draft != null) ShowCost(UIPassiveSuccessionPopup.Instance);
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), "SetCostData")]
        private static class Cost
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(UIPassiveSuccessionPopup __instance)
            {
                if (Draft != null) ShowCost(__instance);
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.EquipBook))]
        private static class Equip
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(BookModel book, ref bool __result)
            {
                if (Draft == null) return true;
                __result = Draft.AddDonor(book);
                if (__result) Refresh(true);
                return false;
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.UnEquipBook))]
        private static class Unequip
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(BookModel book)
            {
                if (Draft == null) return true;
                Draft.RemoveDonor(book);
                Refresh(true);
                return false;
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.OnClickReleaseAllEquipedBookButton))]
        private static class UnequipAll
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix()
            {
                if (Draft == null) return true;
                foreach (var donor in Draft.Donors.ToList()) Draft.RemoveDonor(donor);
                Refresh(true);
                return false;
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.ChangePassive))]
        private static class SelectPassive
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(UIPassiveSuccessionCenterPassiveSlot selectedcenterSlot, ref bool __result)
            {
                if (Draft == null) return true;
                __result = Draft.Select(selectedcenterSlot.CurrentBookModel, selectedcenterSlot.Passivemodel.originpassive.id);
                if (__result) Refresh(false);
                return false;
            }
        }

        private static void RemovePassive(int donorId, LorId id)
        {
            var donor = Draft.Donors.Find(b => b.instanceId == donorId);
            if (donor == null) return;
            Draft.Deselect(donor, id);
            Refresh(false);
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.ReleasePassive))]
        private static class ReleaseFromCenter
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(PassiveModel targetpassive)
            {
                if (Draft == null) return true;
                RemovePassive(targetpassive.BookInstanceId, targetpassive.originpassive.id);
                return false;
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.ReleasePassiveReverse))]
        private static class ReleaseFromLeft
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(UIPassiveSuccessionSlot slot)
            {
                if (Draft == null) return true;
                var row = slot.passivemodel.reservedData;
                RemovePassive(row.receivepassivebookId, row.currentpassive.id);
                return false;
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.OnClickApplyButton))]
        private static class Confirm
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(UIPassiveSuccessionPopup __instance)
            {
                var draft = Draft;
                if (draft == null) return true;
                UIAlarmPopup.instance.SetAlarmText(UIAlarmType.PassiveSuccessionChange, UIAlarmButtonType.YesNo, yes =>
                {
                    if (!yes || draft != Draft || !__instance.IsOpened()) return;
                    if (!draft.Commit(out var error))
                    {
                        UIAlarmPopup.instance.SetAlarmText(error);
                        return;
                    }
                    __instance.CloseDefault();
                    __instance.Close();
                    UISoundManager.instance.PlayEffectSound(UISoundType.Gacha_BookPop);
                    var ui = UI.UIController.Instance;
                    (ui.GetUIPanel(UIPanelType.LibrarianInfo) as UILibrarianInfoPanel).UpdatePanel();
                    if (ui.CurrentUIPhase == UIPhase.Main_ItemList)
                    {
                        var inventory = (UIEquipPageInventoryPanel)ui.GetUIPanel(UIPanelType.ItemList);
                        ui.CallUIPhase(UIPhase.Main_ItemList);
                        inventory.UpdateCenterPanel();
                        inventory.UpdateLeftPanel();
                    }
                    else if (ui.CurrentUIPhase == UIPhase.Librarian_CardList)
                        ((UICardPanel)ui.GetUIPanel(UIPanelType.Page)).LibrarianInfoPanel.SetData(ui.CurrentUnit);
                });
                return false;
            }
        }
    }
}
