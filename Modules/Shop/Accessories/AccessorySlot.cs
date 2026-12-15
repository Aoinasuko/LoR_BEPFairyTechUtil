using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPLibraryShop
{
    internal static class AccessorySlotPatches
    {
        [HarmonyPatch(typeof(UILibrarianInfoInCardPhase), nameof(UILibrarianInfoInCardPhase.SetData))]
        private static class Library
        {
            private static void Postfix(UILibrarianInfoInCardPhase __instance, UnitDataModel data) =>
                AccessorySlot.Bind(__instance.EquipedCardListPanel, data?.bookItem);
        }

        [HarmonyPatch(typeof(UIBattleSettingLibrarianInfoPanel), nameof(UIBattleSettingLibrarianInfoPanel.SetData))]
        private static class Preparation
        {
            private static void Postfix(UIBattleSettingLibrarianInfoPanel __instance, UnitDataModel data, bool ___isSephirahPanel) =>
                AccessorySlot.Bind(__instance.EquipedCardListPanel,
                    ___isSephirahPanel || SparringAccessories.IsCopy(data?.bookItem) ? data?.bookItem : null);
        }

        [HarmonyPatch(typeof(UIEquipPagePreviewPanel), nameof(UIEquipPagePreviewPanel.SetData))]
        private static class KeyPagePreview
        {
            private static void Postfix(UIEquipPagePreviewPanel __instance, BookModel book)
            {
                for (var node = __instance.transform; node != null; node = node.parent)
                    if (node.name == "BEPLibraryShop.Surface") return;
                AccessorySlot.Bind(__instance.EquipedCardListPanel, book);
            }
        }
    }

    internal sealed class AccessorySlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerClickHandler
    {
        private const string NodeName = "BEPLibraryShop.AccessorySlot";
        internal BookModel Book { get; private set; }
        internal TMP_FontAsset Font { get; private set; }
        private AccessoryDef equipped;
        private RectTransform face;
        private AccessoryHoverPopup detail;
        private Image frame;
        private UIPhase popupPhase;

        internal static void Bind(UIEquipCardList list, BookModel book)
        {
            if (list == null) return;
            var existing = list.transform.Find(NodeName);
            var slot = existing != null ? existing.GetComponent<AccessorySlot>() : null;
            bool copy = SparringAccessories.IsCopy(book);
            if (BEPFTU.Base.ExplorationServices.Active || !ShopCatalog.IsPresent(book?.ClassInfo) ||
                (copy ? ShopEconomy.Equipped(book) == null : !Singleton<BookInventoryModel>.Instance.GetBookListAll().Contains(book)))
            {
                if (slot != null) slot.gameObject.SetActive(false);
                return;
            }
            // The two native grids have separate backgrounds and page faces. Measure the
            // backgrounds so an empty or partially filled deck still has a fixed tenth cell.
            var grid = (RectTransform)list.transform.Find("[Layout]DeckBgFrame (1)");
            if (grid == null || grid.childCount < 9) return;
            if (slot == null)
            {
                var node = AccessoryVisual.Child(list.transform, NodeName);
                slot = node.gameObject.AddComponent<AccessorySlot>();
                slot.frame = node.gameObject.AddComponent<Image>();
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(grid);
            var last = grid.GetChild(8).GetComponentInChildren<Image>(true);
            var before = grid.GetChild(7).GetComponentInChildren<Image>(true);
            var rect = (RectTransform)slot.transform;
            rect.position = last.transform.position + (last.transform.position - before.transform.position);
            var corners = new Vector3[4];
            last.rectTransform.GetWorldCorners(corners);
            Vector3 size = list.transform.InverseTransformPoint(corners[2]) - list.transform.InverseTransformPoint(corners[0]);
            rect.sizeDelta = new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y));
            slot.frame.sprite = last.sprite;
            slot.frame.type = last.type;
            slot.frame.material = last.material;
            slot.frame.color = last.color;
            if (slot.Book != book) AccessoryPicker.CloseFor(slot);
            slot.HidePopup();
            slot.Book = book;
            slot.Font = list.GetComponentInChildren<TextMeshProUGUI>(true).font;
            slot.gameObject.SetActive(true);
            slot.Refresh();
        }

        internal void Refresh()
        {
            if (face != null)
            {
                face.gameObject.SetActive(false);
                Destroy(face.gameObject);
            }
            face = AccessoryVisual.Child(transform, "Face");
            AccessoryVisual.Stretch(face);
            face.localScale = new Vector3(.89f, .89f, 1);
            equipped = ShopEconomy.Equipped(Book);
            if (equipped != null) AccessoryVisual.Face(face, equipped);
            else
            {
                var add = AccessoryVisual.Label(face, Font, "+", 63);
                add.color = UIColorManager.Manager.GetUIColor(UIColor.Default);
            }
        }

        internal bool Editable
        {
            get
            {
                if (!ShopEconomy.CanEditBook(Book)) return false;
                var librarian = Book.owner ?? Book.basicBookOwner;
                if (UI.UIController.Instance.CurrentUIPhase != UIPhase.BattleSetting) return true;
                var stage = Singleton<StageController>.Instance.GetStageModel();
                return stage != null && !stage.IsUsedSephirah(librarian?.OwnerSephirah ?? UI.UIController.Instance.CurrentSephirah);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Book == null || AccessoryPicker.IsOpen) return;
            HidePopup();
            if (equipped != ShopEconomy.Equipped(Book)) Refresh();
            if (equipped == null) return;
            popupPhase = UI.UIController.Instance.CurrentUIPhase;
            detail = AccessoryHoverPopup.Show((RectTransform)transform, equipped, eventData,
                "BEPLibraryShop.AccessoryTooltip");
        }

        public void OnPointerExit(PointerEventData data) => HidePopup();

        // Keep the press on this slot so the surrounding deck's selectable does not take its click.
        public void OnPointerDown(PointerEventData data) { }

        public void OnPointerClick(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || !Editable) return;
            HidePopup();
            AccessoryPicker.Open(this);
            data.Use();
        }

        private void LateUpdate()
        {
            if (detail && (UI.UIController.Instance.CurrentUIPhase != popupPhase || equipped != ShopEconomy.Equipped(Book)))
                HidePopup();
        }

        private void HidePopup()
        {
            if (detail) detail.Hide();
            detail = null;
        }

        private void OnDisable()
        {
            HidePopup();
            AccessoryPicker.CloseFor(this);
        }
    }
}
