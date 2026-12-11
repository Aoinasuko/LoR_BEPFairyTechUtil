using System;
using System.Collections.Generic;
using System.Linq;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed partial class CoreFusionWindow
    {
        private sealed class IngredientList
        {
            internal string Query = "";
            internal int Page;
            internal RectTransform Grid;
            internal TMP_InputField Search;
            internal TextMeshProUGUI Counter;
            internal Button Previous, Next;
        }

        private void DrawIngredients()
        {
            BuildIngredientList(IngredientKind.Basis, "FusionBase", 0);
            BuildIngredientList(IngredientKind.Material, "FusionMaterial", 543);
            BuildIngredientList(IngredientKind.Legacy, "FusionLegacy", 1086);
            ForbiddenToggle(footer, "Forbidden Key Page", 11, 8, 400, forbidden, () =>
            {
                forbidden = !forbidden;
                var previous = legacy;
                lists[(int)IngredientKind.Legacy].Page = 0;
                RefreshLegacyMaterials();
                status = previous != null && legacy == null ? L10n.Format("FusionLegacyRemoved", previous.Name) : "";
                Draw();
            });
            string hintKey = CompositionStore.StoryCleared ? "FusionLegacyEligibility" : "FusionEligibility";
            var hint = Label(footer, CompositionPersistence.StorageWarning ??
                (string.IsNullOrEmpty(status) ? L10n.Get(hintKey) : status),
                421, 4, 581, 77, 20, Paper);
            hint.enableAutoSizing = true;
            hint.fontSizeMin = 16;
            hint.fontSizeMax = 20;
            hint.richText = false;
            ActionButton(footer, "UiBack", 1030, 9, 209, 66, Close);
            ActionButton(footer, "FusionNext", 1250, 9, 350, 66, () => { editing = true; status = ""; Draw(); },
                basis != null && material != null && CompositionPersistence.StorageWarning == null);
        }

        private void BuildIngredientList(IngredientKind kind, string title, int x)
        {
            var state = lists[(int)kind];
            var column = Column(panels, kind.ToString(), title, x, 530);
            string name = kind == IngredientKind.Legacy ? legacy?.Name : (kind == IngredientKind.Basis ? basis : material)?.GetName();
            bool canClear = kind == IngredientKind.Legacy && legacy != null;
            var chosen = Line(column, name ?? L10n.Get(kind == IngredientKind.Legacy ? "FusionOptional" : "FusionChoose"),
                17, 58, canClear ? 344 : 496, 43, 24, name == null ? Muted : Paper, TextAlignmentOptions.Center);
            chosen.richText = false;
            if (canClear)
                ActionButton(column, "FusionRemoveLegacy", 366, 61, 140, 37, () => { legacy = null; Draw(); });
            state.Search = TextField(column, "Search", L10n.Get("FusionSearch"), 22, 110, 486);
            state.Search.SetTextWithoutNotify(state.Query);
            state.Search.onValueChanged.AddListener(q => { state.Query = q; state.Page = 0; DrawGrid(kind); });
            state.Grid = Box(column, "Candidates", 15, 167, 500, 498);
            state.Previous = ActionButton(column, "UiPreviousPage", 21, 680, 130, 48, () => { state.Page--; DrawGrid(kind); });
            state.Next = ActionButton(column, "UiNextPage", 379, 680, 130, 48, () => { state.Page++; DrawGrid(kind); });
            state.Counter = Line(column, "", 155, 680, 220, 48, 21, gold, TextAlignmentOptions.Center);
            DrawGrid(kind);
        }

        private void DrawGrid(IngredientKind kind)
        {
            var state = lists[(int)kind];
            HideIngredientPreview();
            Clear(state.Grid);
            if (kind == IngredientKind.Legacy)
                PageOf(state, cards, card => card.Name, (card, index) => CardTile(state, card, index));
            else
            {
                var other = kind == IngredientKind.Basis ? material : basis;
                PageOf(state, books.Where(b => b != other), b => b.GetName(),
                    (book, index) => BookTile(state, kind, book, index));
            }
        }

        private void PageOf<T>(IngredientList state, IEnumerable<T> candidates, Func<T,string> name, Action<T,int> draw)
        {
            string query = state.Query.Trim();
            var matched = candidates.Where(item => query.Length == 0 ||
                (name(item) ?? "").IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            int pages = Mathf.Max(1, (matched.Count + RowsPerPage - 1) / RowsPerPage);
            state.Page = Mathf.Clamp(state.Page, 0, pages - 1);
            SetButtonEnabled(state.Previous, state.Page > 0);
            SetButtonEnabled(state.Next, state.Page + 1 < pages);
            state.Counter.text = (state.Page + 1) + " / " + pages;
            if (matched.Count == 0)
                Line(state.Grid, L10n.Get("FusionNoCandidates"), 5, 151, 490, 77, 24, Muted, TextAlignmentOptions.Center);
            for (int i = 0, start = state.Page * RowsPerPage; i < RowsPerPage && start + i < matched.Count; i++)
                draw(matched[start + i], i);
        }

        private void BookTile(IngredientList state, IngredientKind kind, BookModel book, int index)
        {
            var cell = Cell(state, index);
            var slot = Instantiate(bookTemplate, cell, false);
            var rect = (RectTransform)slot.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(-3, 4);
            rect.localScale = Vector3.one * .96f;
            slot.SetActiveSlot(true);
            slot.SetData(book);
            slot.SetHighlighted(book == basis || book == material);
            foreach (var graphic in slot.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            var group = slot.GetComponent<CanvasGroup>() ?? slot.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            Hit(cell, book.GetName(), book, null, () =>
            {
                if ((kind == IngredientKind.Basis ? basis : material) == book) return;
                if (kind == IngredientKind.Basis) basis = book;
                else material = book;
                selected.Clear();
                transfer = -1;
                ResetEditor();
                status = "";
                Draw();
            });
        }

        private void CardTile(IngredientList state, DiceCardXmlInfo card, int index)
        {
            var cell = Cell(state, index);
            var face = NativePageWidgets.CardFace(cardTemplate, cell, 80, 117, 1.23f);
            face.SetData(new DiceCardItemModel(card));
            var name = NativeCardPreview.TitleOf(face);
            if (name != null)
            {
                name.font = MenuWindow.WithJapaneseFallback(name.font, fonts);
                if (CompositionStore.IsRegistered(card)) name.richText = false;
            }
            bool picked = legacy == card;
            Line(cell, L10n.Format(picked ? "FusionLegacyCostSelected" : "FusionLegacyCost", CoreFusionLore.Cost(card)),
                5, 217, 150, 26, 18, picked ? gold : Paper, TextAlignmentOptions.Center);
            Hit(cell, card.Name, null, card, () =>
            {
                legacy = legacy == card ? null : card;
                status = "";
                Draw();
            });
        }

        private static RectTransform Cell(IngredientList state, int index) =>
            Box(state.Grid, "Page", index % 3 * 166 + 3, index / 3 * 249, 160, 243);

        private void Hit(RectTransform cell, string name, BookModel book, DiceCardXmlInfo card, Action choose)
        {
            var hit = ButtonArea(cell, name, 0, 0, 160, 243, () => { HideIngredientPreview(); choose(); });
            var hover = hit.gameObject.AddComponent<IngredientTileHover>();
            hover.Show = () => ShowIngredientPreview(cell, book, card);
            hover.Hide = () => HideIngredientPreview(cell);
            hover.Scroll = ScrollIngredientPreview;
        }
        private static void Clear(Transform parent)
        {
            foreach (Transform child in parent) Retire(child);
        }

        private static void Portrait(Transform parent, BookModel book, float x, float y, float w, float h)
        {
            var rect = Box(parent, "Portrait", x + w / 2, y + h / 2, w, h);
            rect.pivot = new Vector2(.5f, .5f);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = book.GetThumbSprite() ?? book.bookIcon;
            image.enabled = image.sprite != null;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
    }

    internal sealed class IngredientTileHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler, IScrollHandler
    {
        internal Action Show, Hide;
        internal Action<PointerEventData> Scroll;
        public void OnPointerEnter(PointerEventData data) => Show();
        public void OnPointerExit(PointerEventData data) => Hide();
        public void OnSelect(BaseEventData data) => Show();
        public void OnDeselect(BaseEventData data) => Hide();
        public void OnScroll(PointerEventData data) => Scroll(data);
    }
}
