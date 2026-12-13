using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LOR_DiceSystem;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed partial class CoreFusionWindow
    {
        private RectTransform ingredientPreview, previewAnchor, combatDetail;
        private UIEquipPagePreviewPanel keyDetail;
        private ScrollRect ingredientScroll;
        private BookModel previewBook;
        private DiceCardXmlInfo previewCard;
        private readonly Vector3[] anchorCorners = new Vector3[4];
        private static readonly AccessTools.FieldRef<UIEquipPagePreviewPanel, Image> PreviewPortrait =
            AccessTools.FieldRefAccess<UIEquipPagePreviewPanel, Image>("img_Portrait");
        private static readonly AccessTools.FieldRef<UISetInfoSlotListSc, ScrollRect> PassiveScroll =
            AccessTools.FieldRefAccess<UISetInfoSlotListSc, ScrollRect>("scroll");

        private void ShowIngredientPreview(RectTransform anchor, BookModel book, DiceCardXmlInfo card)
        {
            if (anchor == null || editing || (book == null && card == null)) return;
            if (ingredientPreview == null)
            {
                ingredientPreview = Box(sheet, "Ingredient preview", 0, 0, 0, 0);
                var group = ingredientPreview.gameObject.AddComponent<CanvasGroup>();
                group.interactable = group.blocksRaycasts = false;
            }
            ingredientPreview.gameObject.SetActive(true);
            ingredientPreview.SetAsLastSibling();
            previewAnchor = anchor;
            if (book != null)
            {
                if (combatDetail != null) combatDetail.gameObject.SetActive(false);
                if (keyDetail == null || previewBook != book) RenderIngredientBook(book);
                keyDetail.gameObject.SetActive(true);
            }
            else
            {
                if (keyDetail != null) keyDetail.gameObject.SetActive(false);
                if (combatDetail == null || previewCard != card) RenderIngredientCard(card);
                combatDetail.gameObject.SetActive(true);
            }
            previewBook = book;
            previewCard = card;
            if (ingredientScroll != null)
            {
                ingredientScroll.StopMovement();
                ingredientScroll.verticalNormalizedPosition = 1f;
            }
            PlaceIngredientPreview(anchor);
        }

        private void RenderIngredientBook(BookModel book)
        {
            if (keyDetail == null)
            {
                var inventory = (UIEquipPageInventoryPanel)controller.GetUIPanel(UIPanelType.ItemList);
                keyDetail = ExtendedAttributionDetails.CloneIngredientPreview(inventory.EquipPagePreviewPanel, ingredientPreview);
                BEPFTU.Base.DetachedBookPreview.Mark(keyDetail);
                keyDetail.name = "Key page detail";
                keyDetail.Initialized();
                keyDetail.enabled = false; // The source panel polls the controller's right stick every frame.
                keyDetail.rect_Arrow.gameObject.SetActive(false);
                keyDetail.rect.anchorMin = keyDetail.rect.anchorMax = keyDetail.rect.pivot = new Vector2(0, 1);
                keyDetail.rect.anchoredPosition = Vector2.zero;
            }
            keyDetail.gameObject.SetActive(true);
            keyDetail.cg.alpha = 1;
            // Vanilla only updates this image when a thumbnail exists. Clear the previous
            // book's image when a workshop page has no portrait of its own.
            PreviewPortrait(keyDetail).enabled = false;
            var data = IngredientDisplayBook(book);
            keyDetail.SetData(data);
            // The vanilla stats preview reads class values for these two slots. An individual
            // copy can have different dice/light, as well as different HP and resistances.
            var stats = keyDetail.GetComponentInChildren<UICharacterStatInfoPanel>(true);
            if (!ReferenceEquals(data, book)) stats.SetData(book);
            stats.speedDiceNumText.SetText(book.SpeedDiceNum.ToString());
            stats.playpointText.SetText(book.GetMaxPlayPoint().ToString());
            var skillList = keyDetail.GetComponentInChildren<UISetInfoSlotListSc>(true);
            ingredientScroll = PassiveScroll(skillList);
            skillList.enabled = false;
            float scale = Mathf.Min(1f, (sheet.rect.height - 64f) / keyDetail.rect.rect.height,
                (sheet.rect.width * .36f) / keyDetail.rect.rect.width);
            keyDetail.rect.localScale = Vector3.one * scale;
            ingredientPreview.sizeDelta = keyDetail.rect.rect.size * scale;
            MakePreviewTransparent(keyDetail.transform);
        }

        private static readonly MethodInfo CloneBook = AccessTools.DeclaredMethod(typeof(object), "MemberwiseClone");
        private static readonly AccessTools.FieldRef<BookModel, List<PassiveModel>> PreviewPassives =
            AccessTools.FieldRefAccess<BookModel, List<PassiveModel>>("_activatedAllPassives");

        internal static BookModel IngredientDisplayBook(BookModel book)
        {
            // Opening the native preview normally initializes missing passive slots on the
            // physical book. Let it populate a display copy when a library entry is still lazy.
            if (book.GetPassiveInfoList(false).Count > 0) return book;
            var copy = (BookModel)CloneBook.Invoke(book, null);
            PreviewPassives(copy) = new List<PassiveModel>(book.GetPassiveModelList());
            return copy;
        }

        private void RenderIngredientCard(DiceCardXmlInfo card)
        {
            Retire(combatDetail);
            const float width = 578, height = 450;
            combatDetail = Box(ingredientPreview, "Combat page detail", 0, 0, width, height);
            ingredientPreview.sizeDelta = new Vector2(width, height);
            var name = NativeCardPreview.Show(combatDetail, card, font, isDraft: false);
            if (name != null) name.font = MenuWindow.WithJapaneseFallback(name.font, fonts);
            ingredientScroll = null;
            foreach (var scroll in combatDetail.GetComponentsInChildren<ScrollRect>(true))
                if (scroll.name == "EffectViewport") { ingredientScroll = scroll; break; }
            MakePreviewTransparent(combatDetail);
        }

        private static void MakePreviewTransparent(Transform root)
        {
            // Native card detail creates a raycastable viewport for long effects. Its wheel
            // input comes from the hovered tile, so every visual in the popup can be transparent.
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            foreach (var group in root.GetComponentsInChildren<CanvasGroup>(true))
            {
                group.ignoreParentGroups = false;
                group.interactable = group.blocksRaycasts = false;
            }
            foreach (var selectable in root.GetComponentsInChildren<Selectable>(true))
                selectable.enabled = false;
        }

        private void PlaceIngredientPreview(RectTransform anchor)
        {
            anchor.GetWorldCorners(anchorCorners);
            var left = sheet.InverseTransformPoint(anchorCorners[0]);
            var right = sheet.InverseTransformPoint(anchorCorners[2]);
            var screen = sheet.rect;
            var size = ingredientPreview.sizeDelta;
            const float margin = 12;
            float rightSpace = screen.xMax - right.x, leftSpace = left.x - screen.xMin;
            bool placeRight = rightSpace >= size.x + 2 * margin || rightSpace >= leftSpace;
            float x = (placeRight ? right.x + margin : left.x - margin - size.x) - screen.xMin;
            float y = screen.yMax - (left.y + right.y) * .5f - size.y * .5f;
            ingredientPreview.anchoredPosition = new Vector2(
                Mathf.Clamp(x, margin, screen.width - size.x - margin),
                -Mathf.Clamp(y, margin, screen.height - size.y - margin));
        }

        private void ScrollIngredientPreview(PointerEventData data)
        {
            if (data != null && ingredientPreview != null && ingredientPreview.gameObject.activeSelf &&
                ingredientScroll != null && ingredientScroll.isActiveAndEnabled)
                ingredientScroll.OnScroll(data);
        }

        private void HideIngredientPreview(RectTransform anchor)
        {
            if (previewAnchor == anchor) HideIngredientPreview();
        }

        private void HideIngredientPreview()
        {
            previewAnchor = null;
            if (ingredientPreview != null) ingredientPreview.gameObject.SetActive(false);
        }
    }
}
