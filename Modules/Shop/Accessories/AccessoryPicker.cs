using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPLibraryShop
{
    internal sealed class AccessoryPicker : MonoBehaviour
    {
        private static AccessoryPicker current;
        private const int Columns = 5, VisibleRows = 2;
        private const float RowHeight = 216, ListHeight = VisibleRows * RowHeight, ListWidth = 890;
        private const float Width = 1000, Height = 706;
        private AccessorySlot source;
        private ShopSearch search;
        private AccessoryDef[] available, choices;
        private AccessoryDef worn;
        private RectTransform rows;
        private ScrollRect scroll;
        private TextMeshProUGUI errorMessage, empty;
        private readonly Dictionary<int, GameObject> visibleChoices = new Dictionary<int, GameObject>();
        private int firstRow = -1;
        private UIPhase phase;
        internal static bool IsOpen => current != null;

        internal static void Open(AccessorySlot slot)
        {
            if (!slot.Editable) return;
            if (current != null) current.Close();
            var libraryCanvas = slot.GetComponentInParent<Canvas>().rootCanvas;
            var canvas = (RectTransform)libraryCanvas.transform;
            var cover = AccessoryVisual.Child(canvas, "BEPLibraryShop.AccessoryPicker");
            AccessoryVisual.Stretch(cover);
            // The deck and its nine cards use independently sorted canvases.
            // Keep the modal and its pointer targets together above those layers.
            var modalCanvas = cover.gameObject.AddComponent<Canvas>();
            modalCanvas.overrideSorting = true;
            modalCanvas.sortingLayerID = libraryCanvas.sortingLayerID;
            modalCanvas.sortingOrder = 32760;
            cover.gameObject.AddComponent<GraphicRaycaster>();
            cover.gameObject.AddComponent<Image>().color = new Color(.025f, .018f, .012f, .82f);
            current = cover.gameObject.AddComponent<AccessoryPicker>();
            try { current.Build(slot, canvas); }
            catch { current.Close(); throw; }
        }

        private void Build(AccessorySlot slot, RectTransform canvas)
        {
            source = slot;
            phase = UI.UIController.Instance.CurrentUIPhase;
            worn = ShopEconomy.Equipped(slot.Book);
            available = ShopCatalog.Accessories.Where(a => ShopEconomy.Available(a.Id) > 0 || a.Id == worn?.Id)
                .OrderBy(a => a.Rarity).ThenBy(a => a.Name).ToArray();
            var panel = AccessoryVisual.Child(transform, "Panel");
            panel.sizeDelta = new Vector2(Width, Height);
            float scale = Mathf.Min(1, canvas.rect.width * .96f / Width, canvas.rect.height * .96f / Height);
            panel.localScale = new Vector3(scale, scale, 1);
            panel.gameObject.AddComponent<Image>().color = new Color(.055f, .044f, .033f, .99f);
            ShopSkin.Skin(panel, ShopSkin.PanelFrame, 0, 0, Width, Height);
            ShopSkin.Skin(panel, ShopSkin.TitleBand, 25, 22, 692, 62);
            ShopSkin.Label(panel, ShopText.Get("EquipAccessory"),
                46, 24, 590, 54, 36, ShopSkin.Paper, TextAlignmentOptions.MidlineLeft);
            ShopSkin.Action(panel, "Close", ShopText.Get("Close"), 801, 30, 164, 45, Close, out _);
            var viewport = ShopSkin.Box(panel, "Choices", 42, 170, ListWidth, ListHeight);
            rows = ShopSkin.Box(viewport, "Items", 0, 0, ListWidth, ListHeight);
            var track = ShopSkin.Box(panel, "Scroll", 942, 174, 16, ListHeight - 8);
            scroll = ShopSkin.VerticalScroll(viewport, rows, track);
            scroll.onValueChanged.AddListener(_ => DrawVisible());
            empty = ShopSkin.Label(viewport, "", 15, 120, ListWidth - 30, 128, 25, ShopSkin.Paper);
            errorMessage = ShopSkin.Label(panel, "", 50, 670, 900, 30, 20, ShopSkin.Gold);
            var remove = ShopSkin.Action(panel, "Unequip", ShopText.Get("Unequip"),
                670, 614, 192, 54, () => Choose(null), out _);
            remove.interactable = worn != null;
            search = ShopSearch.Create(panel, 42, 96, 916, 50, ApplyFilter);
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            foreach (var item in visibleChoices.Values) ShopSkin.Retire(item);
            visibleChoices.Clear();
            firstRow = -1;
            choices = search.IsActive ? available.Where(search.Matches).ToArray() : available;
            int rowCount = (choices.Length + Columns - 1) / Columns;
            rows.sizeDelta = new Vector2(ListWidth, Mathf.Max(ListHeight, rowCount * RowHeight));
            scroll.StopMovement();
            rows.anchoredPosition = Vector2.zero;
            errorMessage.text = ShopSave.Readable ? "" : ShopText.Get("SaveUnavailable");
            empty.text = choices.Length == 0 && ShopSave.Readable
                ? ShopText.Get(available.Length == 0 ? "AccessoryShopHint" : "NoMatches") : "";
            DrawVisible();
        }

        private void DrawVisible()
        {
            if (!ShopSave.Readable || choices == null) return;
            int row = Mathf.Max(0, Mathf.FloorToInt(rows.anchoredPosition.y / RowHeight));
            if (row == firstRow) return;
            firstRow = row;
            int start = row * Columns;
            int end = Mathf.Min(choices.Length, start + (VisibleRows + 1) * Columns);
            foreach (var index in visibleChoices.Keys.Where(i => i < start || i >= end).ToArray())
            {
                ShopSkin.Retire(visibleChoices[index]);
                visibleChoices.Remove(index);
            }
            for (int index = start; index < end; index++)
                if (!visibleChoices.ContainsKey(index)) visibleChoices.Add(index, CreateChoice(index));
        }

        private GameObject CreateChoice(int index)
        {
            var def = choices[index];
            float cellWidth = ListWidth / Columns;
            float x = index % Columns * cellWidth + (cellWidth - 150) / 2;
            var item = ShopSkin.Box(rows, "AccessoryChoice", x, index / Columns * RowHeight, 150, 208);
            item.gameObject.AddComponent<Image>().color = Color.clear;
            var face = ShopSkin.Box(item, "Page", 9, 2, 132, 164);
            AccessoryVisual.Face(face, def);
            string label = worn?.Id == def.Id ? ShopText.Get("Equipped") : ShopText.Get("Quantity", ShopEconomy.Available(def.Id));
            ShopSkin.Label(item, label, 0, 166, 150, 36, 20, ShopSkin.Gold);
            var pointer = item.gameObject.AddComponent<ChoicePointer>();
            pointer.Accessory = def;
            pointer.Choose = () => Choose(def);
            return item.gameObject;
        }

        private void Choose(AccessoryDef accessory)
        {
            if (!source.Editable) { Close(); return; }
            if (!ShopEconomy.TryEquip(source.Book, accessory?.Id, out var message))
            {
                errorMessage.text = message;
                return;
            }
            var activeSlots = source.GetComponentInParent<Canvas>().rootCanvas.GetComponentsInChildren<AccessorySlot>();
            foreach (var slot in activeSlots)
                if (slot.Book == source.Book) slot.Refresh();
            UISoundManager.instance.PlayEffectSound(UISoundType.Card_Apply);
            Close();
        }

        internal static void CloseFor(AccessorySlot slot)
        {
            if (current != null && current.source == slot) current.Close();
        }

        private void LateUpdate()
        {
            if (source == null || !source.isActiveAndEnabled || UI.UIController.Instance.CurrentUIPhase != phase) Close();
        }

        private void Close()
        {
            if (current == this) current = null;
            ShopSkin.Retire(gameObject);
        }

        [HarmonyPatch(typeof(UIPopupWindowManager), nameof(UIPopupWindowManager.OnESC))]
        private static class Escape
        {
            private static bool Prefix()
            {
                if (current == null) return true;
                if (current.search != null && current.search.ConsumeEscape()) return false;
                current.Close();
                return false;
            }
        }
    }

    internal sealed class ChoicePointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        internal AccessoryDef Accessory;
        internal System.Action Choose;
        private AccessoryHoverPopup popup;

        public void OnPointerEnter(PointerEventData data)
        {
            if (popup == null)
                popup = AccessoryHoverPopup.Show((RectTransform)transform, Accessory, data, "BEPLibraryShop.PickerDetail");
        }

        public void OnPointerExit(PointerEventData data) => HidePopup();
        private void OnDisable() => HidePopup();

        private void HidePopup()
        {
            if (popup != null) popup.Hide();
            popup = null;
        }

        public void OnPointerClick(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left && !data.dragging) Choose();
        }
    }
}
