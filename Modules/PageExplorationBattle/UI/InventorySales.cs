using System;
using System.Collections.Generic;
using System.Linq;
using BEPFTU.Base;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.PageExplorationBattle
{
    [HarmonyPatch(typeof(UIPopupWindowManager), "Update")]
    internal static class InventorySales
    {
        private static readonly AccessTools.FieldRef<UIEquipPageScrollList, List<BookModel>> Books =
            typeof(UIEquipPageScrollList).FieldRefAccess<List<BookModel>>("currentBookModelList");
        private static readonly AccessTools.FieldRef<UIEquipPageScrollList, UIStoryGradeFilter> Grades =
            typeof(UIEquipPageScrollList).FieldRefAccess<UIStoryGradeFilter>("GradeFilter");
        private static readonly AccessTools.FieldRef<UIInvenCardListScroll, List<DiceCardItemModel>> Cards =
            typeof(UIInvenCardListScroll).FieldRefAccess<List<DiceCardItemModel>>("_currentCardListForFilter");

        [HarmonyPriority(Priority.Last)]
        [HarmonyAfter(ModPaths.PackageId + ".pageappend")]
        private static bool Prefix(UIPopupWindowManager __instance)
        {
            if (!Exploration.Active || Reception.Active) return true;
            if (Input.GetKeyDown(KeyCode.Z))
            {
                if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
                    Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) ||
                    Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) return true;
                return HandleTransfer(__instance, Input.mousePosition);
            }
            bool control = Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl);
            bool shift = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
            bool bulk = (control && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
                || (shift && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)));
            if (!control && !bulk) return true;
            return HandleSale(__instance, bulk, Input.mousePosition);
        }

        private static bool HandleSale(UIPopupWindowManager manager, bool bulk, Vector2 position) =>
            HandleAction(manager, position, bulk, transfer: false);

        private static bool HandleTransfer(UIPopupWindowManager manager, Vector2 position) =>
            HandleAction(manager, position, bulk: false, transfer: true);

        private static bool HandleAction(UIPopupWindowManager manager, Vector2 position, bool bulk, bool transfer)
        {
            if (!Exploration.Active || Reception.Active || !manager) return true;
            var ui = UI.UIController.Instance;
            var events = EventSystem.current;
            if (!ui || !ui.isActiveAndEnabled || !events || ui.AllCheckOpen() || manager.AllCheckOpen()
                || UIAlarmPopup.instance.IsOpened() || manager.mainTutorialMnager?.IsOpenedTutorialPanel() == true
                || (ui.CurrentUIPhase != UIPhase.Main_ItemList && ui.CurrentUIPhase != UIPhase.Librarian_CardList))
                return true;
            var selected = events.currentSelectedGameObject;
            if (!bulk && selected && (selected.GetComponentInParent<TMP_InputField>()?.isFocused == true
                || selected.GetComponentInParent<InputField>()?.isFocused == true)) return true;
            try
            {
                var books = new List<BookModel>();
                var cards = new List<LorId>();
                if (bulk) CollectFiltered(ui, books, cards);
                else CollectHovered(events, position, ui.CurrentUIPhase, books, cards);
                books.RemoveAll(book => !Exploration.Session.Owns(book));
                cards.RemoveAll(id => !LibrarySession.IsGenerated(id));
                if (books.Count == 0 && cards.Count == 0) return true;
                if (transfer)
                    PageSale.OfferTransfer(Exploration.Session, books.SingleOrDefault(), cards.SingleOrDefault());
                else
                    Exploration.OfferSale(books, cards, bulk);
            }
            catch (Exception ex) { ExplorationUI.Report(ex); }
            return false;
        }

        // Raycast only on the key press. Recycled inventory slots and hover fields can
        // still reference a previous model after scrolling or closing a popup.
        private static void CollectHovered(EventSystem events, Vector2 position, UIPhase phase, List<BookModel> books, List<LorId> cards)
        {
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = position }, hits);
            if (hits.Count == 0) return;
            var hit = hits[0].gameObject;
            if (phase == UIPhase.Main_ItemList)
            {
                var slot = hit.GetComponentInParent<UIOriginEquipPageSlot>();
                if ((slot is UIInvenEquipPageSlot || slot is UIInvenLeftEquipPageSlot) &&
                    !slot.IsEmptyBook && slot.BookDataModel != null)
                    books.Add(slot.BookDataModel);
            }
            else
            {
                var slot = hit.GetComponentInParent<UIInvenCardSlot>();
                if (slot && !slot.IsEmpty && slot.CardModel != null)
                    cards.Add(slot.CardModel.GetID());
            }
        }

        // Snapshot the complete filtered list, including rows not currently rendered.
        // An empty filter must never silently mean the whole collection.
        private static void CollectFiltered(UI.UIController ui, List<BookModel> books, List<LorId> cards)
        {
            if (ui.CurrentUIPhase == UIPhase.Main_ItemList)
            {
                var list = ((UIEquipPageInventoryPanel)ui.GetUIPanel(UIPanelType.ItemList)).EquipPageScrollListPanel;
                if (CoreSearch.IsFiltered || Grades(list).GetStoryGradeFilter().Count > 0)
                    books.AddRange(Books(list).Distinct());
                return;
            }

            var inventory = ((UICardPanel)ui.GetUIPanel(UIPanelType.Page)).InvenCardList;
            var filter = inventory.CardFilter;
            if (!string.IsNullOrWhiteSpace(filter.CheckSearchKey()) || inventory.GradeFilter.GetStoryGradeFilter().Count > 0
                || filter.CheckCardCostFilter().Count > 0 || filter.GetDetailFilter().isValid)
                cards.AddRange(Cards(inventory).Select(card => card.GetID()).Distinct());
        }
    }
}
