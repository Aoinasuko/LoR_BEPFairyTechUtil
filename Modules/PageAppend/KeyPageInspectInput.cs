using System.Collections.Generic;
using System.Reflection;
using DeviceOfHermes;
using HarmonyLib;
using LOR_Input;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal static class KeyPageInspectInput
    {
        private static readonly AccessTools.FieldRef<UICharacterBookSlot, TextMeshProUGUI> CharacterName =
            typeof(UICharacterBookSlot).FieldRefAccess<TextMeshProUGUI>("BookName");
        private static readonly AccessTools.FieldRef<UIPassiveSuccessionBookSlot, TextMeshProUGUI> SourceName =
            typeof(UIPassiveSuccessionBookSlot).FieldRefAccess<TextMeshProUGUI>("txt_bookname");
        private static readonly AccessTools.FieldRef<UIBattleSettingLibrarianInfoPanel, TextMeshProUGUI> PreparationName =
            typeof(UIBattleSettingLibrarianInfoPanel).FieldRefAccess<TextMeshProUGUI>("txt_BookName");
        private static readonly AccessTools.FieldRef<UIPassiveSuccessionEquipBookSlot, bool> DonorEmpty =
            typeof(UIPassiveSuccessionEquipBookSlot).FieldRefAccess<bool>("isEmpty");
        private static readonly AccessTools.FieldRef<UIPassiveEquipBookSlot, CanvasGroup> AttributedRoot =
            typeof(UIPassiveEquipBookSlot).FieldRefAccess<CanvasGroup>("cg_DataRoot");
        private static readonly AccessTools.FieldRef<UIPassiveEquipBookSlot, BookModel> AttributedBook =
            typeof(UIPassiveEquipBookSlot).FieldRefAccess<BookModel>("bookmodel");
        private static readonly AccessTools.FieldRef<UIEquipPagePreviewPanel, BookModel> PreviewBook =
            typeof(UIEquipPagePreviewPanel).FieldRefAccess<BookModel>("bookDataModel");
        private static readonly AccessTools.FieldRef<UIEquipPageModelPreviewPanel, BookModel> ModelBook =
            typeof(UIEquipPageModelPreviewPanel).FieldRefAccess<BookModel>("bookDataModel");
        private static readonly AccessTools.FieldRef<UILibrarianEquipBookInfoPanel, UnitDataModel> EquippedUnit =
            typeof(UILibrarianEquipBookInfoPanel).FieldRefAccess<UnitDataModel>("unitData");
        private static readonly AccessTools.FieldRef<UIBattleSettingLibrarianInfoPanel, UnitDataModel> PreparationUnit =
            typeof(UIBattleSettingLibrarianInfoPanel).FieldRefAccess<UnitDataModel>("unitdata");

        private static UIPhase openedPhase;
        private static UIPopup openedPopup;
        private static int closedFrame = -1;

        // Only query the frontmost raycast. For example, an alarm displayed over the
        // attribution screen must never expose a donor under the alarm's background.
        internal static BookModel HoveredBook(Vector2 screenPosition)
        {
            return FindBook(screenPosition, out _);
        }

        internal static bool TryOpenAt(Vector2 position)
        {
            if (KeyPageInspector.IsOpen) return false;
            var book = FindBook(position, out var popup);
            if (book?.ClassInfo == null || book.ClassInfo.isError) return false;
            openedPhase = UI.UIController.Instance.CurrentUIPhase;
            openedPopup = popup;
            KeyPageInspector.Open(book);
            return KeyPageInspector.IsOpen;
        }

        private static BookModel FindBook(Vector2 position, out UIPopup popup)
        {
            popup = null;
            var ui = UI.UIController.Instance;
            var events = EventSystem.current;
            if (!ui || !ui.isActiveAndEnabled || events == null ||
                (UIAlarmPopup.instance && UIAlarmPopup.instance.IsOpened()) ||
                SingletonBehavior<UIPopupWindowManager>.Instance.AllCheckOpen()) return null;

            var selected = events.currentSelectedGameObject;
            if (selected != null && (selected.GetComponentInParent<TMP_InputField>()?.isFocused == true ||
                                     selected.GetComponentInParent<InputField>()?.isFocused == true)) return null;

            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = position }, hits);
            if (hits.Count == 0) return null;
            var hit = hits[0].gameObject;
            popup = hit.GetComponentInParent<UIPopup>();
            if (ui.AllCheckOpen() && (popup == null || !popup.IsOpened())) return null;

            // Inspect the nearest binding so a donor inside another page's preview
            // resolves to the donor. Empty native slots can retain their previous model.
            foreach (var component in hit.GetComponentsInParent<MonoBehaviour>())
            {
                switch (component)
                {
                    case UIOriginCardList _:
                        return null;
                    case UIOriginEquipPageSlot slot:
                        if (slot.IsEmptyBook || (slot is UIEquipPageCustomizeSlot skin && skin.workshopData != null))
                            return null;
                        return slot.BookDataModel;
                    case UICharacterBookSlot character:
                        return IsDisplayedName(CharacterName(character), character.BookModel) ? character.BookModel : null;
                    case UIPassiveSuccessionBookSlot source:
                        return IsDisplayedName(SourceName(source), source.CurrentBookModel) ? source.CurrentBookModel : null;
                    case UIPassiveSuccessionEquipBookSlot donor:
                        return DonorEmpty(donor) ? null : donor.CurrentBookModel;
                    case UIPassiveSuccessionCenterEquipBookSlot center:
                        return center.CurrentBookModel;
                    case UIPassiveEquipBookSlot attributed:
                        return AttributedRoot(attributed).alpha > 0f ? AttributedBook(attributed) : null;
                    case UIPassiveSuccessionPreviewBookPanel attributionPreview:
                        return attributionPreview.CurrentBookModel;
                    case UIEquipPagePreviewPanel preview:
                        return preview.isActive ? PreviewBook(preview) : null;
                    case UIEquipPageModelPreviewPanel modelPreview:
                        return modelPreview.isActive ? ModelBook(modelPreview) : null;
                    case UILibrarianEquipBookInfoPanel equipped:
                        return EquippedUnit(equipped)?.bookItem;
                    case UIBattleSettingLibrarianInfoPanel preparation:
                        var book = PreparationUnit(preparation)?.bookItem;
                        return IsDisplayedName(PreparationName(preparation), book) ? book : null;
                    case UIGachaEquipSlot reward:
                        return reward._book;
                }
            }
            return null;
        }

        private static bool IsDisplayedName(TextMeshProUGUI label, BookModel book) =>
            book?.ClassInfo != null && label.text == book.GetName();

        private static void Close()
        {
            closedFrame = Time.frameCount;
            openedPopup = null;
            KeyPageInspector.Close();
        }

        private static void GoBack()
        {
            // The native cancel callback and the Escape key can arrive in the same frame.
            if (closedFrame == Time.frameCount) return;
            if (KeyPageInspector.BackToOverview()) closedFrame = Time.frameCount;
            else Close();
        }

        [HarmonyPatch(typeof(UIPopupWindowManager), "Update")]
        private static class ReadKey
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix()
            {
                if (KeyPageInspector.IsOpen)
                {
                    var ui = UI.UIController.Instance;
                    if (!ui || !ui.isActiveAndEnabled || openedPhase != ui.CurrentUIPhase ||
                        (openedPopup != null && !openedPopup.IsOpened()) ||
                        Input.GetKeyDown(KeyCode.P))
                        Close();
                    else if (Input.GetKeyDown(KeyCode.Escape)) GoBack();
                    // Also keep F1 from opening the manual under this overlay.
                    return false;
                }
                if (Input.GetKeyDown(KeyCode.P) && !Input.GetKeyDown(KeyCode.Escape) &&
                    TryOpenAt(Input.mousePosition)) return false;
                return closedFrame != Time.frameCount;
            }
        }

        [HarmonyPatch(typeof(UIPopupWindowManager), nameof(UIPopupWindowManager.OnESC))]
        private static class Cancel
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix()
            {
                if (KeyPageInspector.IsOpen) { GoBack(); return false; }
                return closedFrame != Time.frameCount;
            }
        }

        // The native mouse/scroll dispatch still runs. Only the game's controller
        // shortcuts and the same-frame submit/cancel that might reach the restored
        // selection are suppressed. Aside from its own buttons the overlay is read-only.
        [HarmonyPatch]
        private static class BackgroundInput
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var name in new[] { "OnRBEvent", "OnLBEvent", "OnRTEvent", "OnLTEvent", "OnLeftMenuEvent" })
                    yield return typeof(UIControlManager).Method(name);
                yield return typeof(LOR_InputModule).Method("SendSubmitEventToSelectedObject");
                yield return typeof(LOR_InputModule).Method("SendMoveEventToSelectedObject");
            }

            [HarmonyPriority(Priority.Last)]
            private static bool Prefix() => !KeyPageInspector.IsOpen && closedFrame != Time.frameCount;
        }
    }
}
