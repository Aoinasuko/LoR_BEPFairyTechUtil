using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BEPLibraryShop
{
    internal sealed class ShopPreview
    {
        // The nine native slot labels follow GiftPosition order.
        private static readonly string[] SymbolParts =
            { "eye", "nose", "cheek", "mouth", "ear", "headdress1", "headdress2", "headdress3", "headdress4" };
        private readonly UIEquipDeckCardSlot combatFace;
        private readonly UIDetailCardSlot combatDetails;
        private readonly UIEquipPagePreviewPanel keyDetails;
        private readonly HashSet<string> warnings = new HashSet<string>();

        internal ShopPreview(UI.UIController ui)
        {
            var equip = ui.GetUIPanel(UIPanelType.Page);
            combatFace = equip.GetComponentInChildren<UIEquipDeckCardSlot>(true);
            combatDetails = equip.GetComponentInChildren<UICardEquipInfoPanel>(true).GetComponentInChildren<UIDetailCardSlot>(true);
            keyDetails = ((UIEquipPageInventoryPanel)ui.GetUIPanel(UIPanelType.ItemList)).EquipPagePreviewPanel;
        }

        internal static string NameOf(ShopItem item)
        {
            switch (item.Kind)
            {
                case ShopKind.BattlePage: return item.Card.Name;
                case ShopKind.KeyPage: return item.Book.Name;
                case ShopKind.BattleSymbol: return item.Symbol.GetName();
                default: return item.Accessory.Name;
            }
        }

        internal void Render(RectTransform area, ShopItem item, bool detail)
        {
            var content = item.Kind == ShopKind.Accessory || item.Kind == ShopKind.BattleSymbol
                ? AccessoryVisual.Child(area, "Page") : PreviewMaterials.Create(area, "Page");
            AccessoryVisual.Stretch(content);
            try
            {
                switch (item.Kind)
                {
                    case ShopKind.Accessory:
                        if (detail) AccessoryVisual.Detail(content, item.Accessory);
                        else AccessoryVisual.Face(content, item.Accessory);
                        break;
                    case ShopKind.BattleSymbol:
                        ShowSymbol(content, item.Symbol, detail);
                        break;
                    case ShopKind.KeyPage:
                        var book = new BookModel(item.Book);
                        if (detail)
                        {
                            book.TryGainUniquePassive();
                            ShowBook(content, book);
                        }
                        else BookFace(content, book);
                        break;
                    case ShopKind.BattlePage:
                        ShowCombat(content, new DiceCardItemModel(item.Card), detail);
                        break;
                }
                MakeReadOnly(content);
            }
            catch (Exception ex)
            {
                // An external rarity or page renderer may reject items that remain valid for trade.
                ShopSkin.Retire(content.gameObject);
                if (warnings.Add(item.Kind + "/" + item.Id + "/" + detail))
                    Debug.LogWarning("[B.E.P LibraryShop] Preview " + item.Id + ": " + ex.GetBaseException());
                ShopSkin.Skin(area, ShopSkin.PanelFrame, 0, 0, area.rect.width, area.rect.height);
                ShopSkin.Label(area, NameOf(item), 12, 12, area.rect.width - 24, area.rect.height - 24, 26, ShopSkin.Paper);
            }
        }

        private static Sprite SymbolIcon(GiftModel gift)
        {
            var icon = BEPFTU.Base.BattleSymbolServices.Icon?.Invoke(gift);
            if (icon != null) return icon;
            var appearance = Resources.Load<GiftAppearance>(gift.GetResourcePath());
            if (appearance is GiftAppearance_Aura) return UISpriteDataManager.instance.GiftAuraIcon;
            if (appearance == null) return null;
            // Some prefabs have only a side view. Keep the name and effect readable.
            var renderers = appearance.GetSpriteRenderers();
            return renderers.Find(renderer => renderer != null && renderer.sprite != null)?.sprite;
        }

        private static void ShowSymbol(RectTransform area, GiftModel gift, bool detail)
        {
            float w = area.rect.width, h = area.rect.height;
            area.gameObject.AddComponent<Image>().color = new Color32(17, 14, 11, 251);
            ShopSkin.Skin(area, ShopSkin.PanelFrame, 0, 0, w, h).color = ShopSkin.Gold;
            ShopSkin.Skin(area, ShopSkin.TitleBand, 4, 8, w - 8, 58);
            ShopSkin.Label(area, gift.GetName(), 12, 8, w - 24, 58, detail ? 32 : 26, ShopSkin.Paper);

            float left = detail ? 210 : w;
            var frame = ShopSkin.Box(area, "Symbol icon", left / 2, 144, left - 42, 130);
            var icon = BEPFTU.Base.BattleSymbolIcon.Create(frame.gameObject);
            icon.rectTransform.pivot = new Vector2(.5f, .5f);
            icon.sprite = SymbolIcon(gift);
            icon.enabled = icon.sprite != null;
            string part = TextDataModel.GetText("ui_gift_" + SymbolParts[(int)gift.ClassInfo.Position]);
            ShopSkin.Label(area, part, 12, 216, left - 24, 46, 24, ShopSkin.Gold);
            if (!detail) return;
            var description = ShopSkin.Label(area, gift.GiftDesc, left, 74, w - left - 26, h - 145,
                25, ShopSkin.Paper, TextAlignmentOptions.MidlineLeft);
            description.fontSizeMin = 15;
            ShopSkin.Skin(area, ShopSkin.ShelfLine, 18, h - 62, w - 36, 4);
            ShopSkin.Label(area, ShopText.Get("SymbolHint"), 18, h - 55, w - 36, 45, 21, ShopSkin.Gold);
        }

        private void ShowCombat(RectTransform area, DiceCardItemModel model, bool detail)
        {
            area.gameObject.SetActive(false);
            UIOriginCardSlot slot = detail ? (UIOriginCardSlot)Object.Instantiate(combatDetails, area, false)
                                           : Object.Instantiate(combatFace, area, false);
            area.gameObject.SetActive(true);
            var root = (RectTransform)slot.transform;
            root.localScale = Vector3.one;
            root.localRotation = Quaternion.identity;
            slot.gameObject.SetActive(true);
            slot.SetActiveSlot(true);
            if (detail)
                AccessTools.Field(typeof(UIDetailCardSlot), "OnKeyword").SetValue(slot, false);
            try { slot.SetData(model); }
            catch (Exception e) when ((e is IndexOutOfRangeException || e is ArgumentOutOfRangeException)
                && (model.GetRarity() < Rarity.Common || model.GetRarity() > Rarity.Unique))
            {
                // Give rarity-provider patches the first render. Vanilla indexes the range-icon
                // palette directly when the provider hasn't installed a renderer for this slot.
                var display = model.ClassInfo.Copy();
                if (ReferenceEquals(display, model.ClassInfo)) throw;
                display.Rarity = Rarity.Common;
                slot.SetData(new DiceCardItemModel(display));
            }
            if (slot.selectable != null) slot.selectable.gameObject.SetActive(false);
            var left = (RectTransform)root.Find("[Rect]Pivot/[Rect]LeftPanel/[Rect]NormalFrame");
            var right = detail ? (RectTransform)root.Find("[Rect]Pivot/[Rect]RightPanel/[Rect]Frame/[Image]BgFrame") : null;
            Fit(area, root, left, right);
        }

        private void ShowBook(RectTransform area, BookModel book)
        {
            area.gameObject.SetActive(false);
            var panel = Object.Instantiate(keyDetails, area, false);
            BEPFTU.Base.DetachedBookPreview.Mark(panel);
            area.gameObject.SetActive(true);
            panel.gameObject.SetActive(true);
            panel.Initialized();
            panel.SetData(book);
            panel.cg.alpha = 1f;
            panel.rect_Arrow.gameObject.SetActive(false);
            var root = (RectTransform)panel.transform;
            var background = (RectTransform)root.Find("[Rect]Content/[Rect]Frame/[Image]BlackBg");
            Fit(area, root, background, null);
        }

        private static void BookFace(RectTransform area, BookModel book)
        {
            float w = area.rect.width, h = area.rect.height;
            var panel = ShopSkin.Skin(area, ShopSkin.PanelFrame, 0, 0, w, h);
            panel.color = UIColorManager.Manager.GetEquipRarityColor(book.Rarity);
            const float captionHeight = 48;
            var portrait = ShopSkin.Box(area, "Portrait", 12, 8, w - 24, h - captionHeight - 12).gameObject.AddComponent<Image>();
            portrait.sprite = book.GetThumbSprite() ?? book.bookIcon;
            portrait.enabled = portrait.sprite != null;
            portrait.preserveAspect = true;
            portrait.rectTransform.pivot = new Vector2(.5f, .5f);
            portrait.rectTransform.anchoredPosition = new Vector2(w * .5f, -8 - portrait.rectTransform.rect.height * .5f);
            float captionTop = h - captionHeight - 4;
            ShopSkin.Skin(area, ShopSkin.TitleBand, 1, captionTop, w - 2, captionHeight);
            ShopSkin.Label(area, book.GetName(), 6, captionTop, w - 12, captionHeight, 26, ShopSkin.Paper);
        }

        private static void Fit(RectTransform area, RectTransform root, RectTransform frame, RectTransform second)
        {
            root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;
            root.anchoredPosition = Vector2.zero;
            var points = new Vector3[4];
            frame.GetWorldCorners(points);
            var bounds = new Bounds(root.InverseTransformPoint(points[0]), Vector3.zero);
            foreach (var point in points) bounds.Encapsulate(root.InverseTransformPoint(point));
            if (second)
            {
                second.GetWorldCorners(points);
                foreach (var point in points) bounds.Encapsulate(root.InverseTransformPoint(point));
            }
            float scale = Mathf.Min(area.rect.width / bounds.size.x, area.rect.height / bounds.size.y);
            root.localScale = new Vector3(scale, scale, 1);
            root.anchoredPosition = -(Vector2)bounds.center * scale;
        }

        private static void MakeReadOnly(RectTransform content)
        {
            foreach (var caster in content.GetComponentsInChildren<GraphicRaycaster>(true)) caster.enabled = false;
            foreach (var canvas in content.GetComponentsInChildren<Canvas>(true)) canvas.overrideSorting = false;
            foreach (var graphic in content.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            foreach (var selectable in content.GetComponentsInChildren<Selectable>(true))
            {
                selectable.transition = Selectable.Transition.None;
                selectable.enabled = false;
            }
            var group = content.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
        }
    }
}
