using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LOR_Input;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.FavoriteFolder
{
    [HarmonyPatch(typeof(UIPopupWindowManager), "Update")]
    internal static class FavoriteInput
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            if (FolderPicker.IsOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)) FolderPicker.Close();
                return false;
            }
            if (FolderPicker.BlockInput) return false;
            if (!Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Escape) ||
                Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
                Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) return true;
            return !TryOpenAt(Input.mousePosition);
        }

        internal static bool TryOpenAt(Vector2 position)
        {
            var ui = UI.UIController.Instance;
            var events = EventSystem.current;
            if (!ui || !ui.isActiveAndEnabled || !events || FolderPicker.BlockInput ||
                (ui.CurrentUIPhase != UIPhase.Librarian_CardList && ui.CurrentUIPhase != UIPhase.Main_ItemList &&
                 ui.CurrentUIPhase != UIPhase.Librarian && ui.CurrentUIPhase != UIPhase.BattleSetting)) return false;
            var popups = SingletonBehavior<UIPopupWindowManager>.Instance;
            if (!popups || popups.AllCheckOpen() || ui.AllCheckOpen() || UIAlarmPopup.instance.IsOpened() ||
                popups.mainTutorialMnager.IsOpenedTutorialPanel() || UIPassiveSuccessionPopup.Instance.isActiveAndEnabled ||
                UICardListDetailFilterPopup.Instance.IsOpened()) return false;

            var selected = events.currentSelectedGameObject;
            if (selected && (selected.GetComponentInParent<TMP_InputField>()?.isFocused == true ||
                selected.GetComponentInParent<InputField>()?.isFocused == true)) return false;

            // Recycled slots may have changed since OnPointerEnter. Resolve the page
            // from the frontmost current hit, never through a modal or another page.
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = position }, hits);
            if (hits.Count == 0) return false;
            var hit = hits[0].gameObject;
            if (!hit || CombatPages.IsFolder(hit)) return false;
            var prep = hit.GetComponentInParent<UIBattleSettingLibrarianInfoPanel>();
            if (prep && !Traverse.Create(prep).Field<bool>("isSephirahPanel").Value) return false;
            var card = hit.GetComponentInParent<UIOriginCardSlot>();
            if (card)
            {
                if (card is UIInvenCardSlot inv && inv.IsEmpty || card is UIEquipDeckCardSlot deck && deck.IsEmpty ||
                    card.CardModel?.ClassInfo == null) return false;
                var model = card.CardModel;
                return FolderPicker.Open(model.GetID(), 0, model.GetName(), Favorites.Folder(model));
            }
            var book = BookAt(hit, position);
            if (book?.ClassInfo == null || book.ClassInfo.isError || book.instanceId <= 0 ||
                Singleton<BookInventoryModel>.Instance.GetBookByInstanceId(book.instanceId) != book) return false;
            return FolderPicker.Open(book.BookId, book.instanceId, book.GetName(), Favorites.Folder(book));
        }

        private static bool OverBookTitle(Component panel, Vector2 position)
        {
            var fields = Traverse.Create(panel);
            var name = fields.Field<TextMeshProUGUI>("txt_BookName").Value;
            var icon = fields.Field<Image>("img_BookIcon").Value;
            if (!name || !name.isActiveAndEnabled || !name.canvas) return false;
            var canvas = name.canvas.rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.RectangleContainsScreenPoint(name.rectTransform, position, camera) ||
                (icon && icon.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(icon.rectTransform, position, camera));
        }

        private static BookModel BookAt(GameObject hit, Vector2 position)
        {
            // The deck's background receives the pointer over the equipped
            // Key Page name. The name itself is not a raycast target.
            var page = hit.GetComponentInParent<UICardPanel>();
            if (page && page.EquipInfoDeckPanel.isActiveAndEnabled && !page.EquipInfoDeckPanel.idDeckListActive &&
                OverBookTitle(page.EquipInfoDeckPanel, position))
                return page.EquipInfoDeckPanel.Unitdata?.bookItem;
            if (hit.GetComponentInParent<UIOriginCardList>()) return null;
            foreach (var component in hit.GetComponentsInParent<MonoBehaviour>())
            {
                switch (component)
                {
                    case UIOriginEquipPageSlot slot:
                        return slot.IsEmptyBook ? null : slot.BookDataModel;
                    case UIEquipPagePreviewPanel preview:
                        return preview.isActive ? Traverse.Create(preview).Field<BookModel>("bookDataModel").Value : null;
                    case UIEquipPageModelPreviewPanel model:
                        return model.isActive ? Traverse.Create(model).Field<BookModel>("bookDataModel").Value : null;
                    case UICharacterBookSlot current:
                        return current.BookModel;
                    case UILibrarianInfoInCardPhase librarian when OverBookTitle(librarian, position):
                        return Traverse.Create(librarian).Field<UnitDataModel>("unitdata").Value?.bookItem;
                    case UIBattleSettingLibrarianInfoPanel prep when OverBookTitle(prep, position):
                        return Traverse.Create(prep).Field<UnitDataModel>("unitdata").Value?.bookItem;
                }
            }
            return null;
        }
    }

    // Esc, right-click and controller events must not also leave the editor
    // underneath the picker, including on the frame where the picker closes.
    [HarmonyPatch]
    internal static class BackgroundInput
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(UILibrarianInfoPanel), nameof(UILibrarianInfoPanel.Update));
            yield return AccessTools.Method(typeof(UIBattleSettingPanel), "Update");
            yield return AccessTools.Method(typeof(LOR_InputModule), "SendSubmitEventToSelectedObject");
            yield return AccessTools.Method(typeof(LOR_InputModule), "SendMoveEventToSelectedObject");
            foreach (var name in new[] { "OnRBEvent", "OnLBEvent", "OnRTEvent", "OnLTEvent", "OnLeftMenuEvent" })
                yield return AccessTools.Method(typeof(UIControlManager), name);
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix() => !FolderPicker.BlockInput;
    }
}
