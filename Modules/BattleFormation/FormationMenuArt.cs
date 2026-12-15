using System;
using System.Collections.Generic;
using System.Linq;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPSaveBattleFormation
{
    internal sealed partial class FormationMenu
    {
        private const string RowSkin = "[Rect]LeftPanel/[Rect]Frames/[Rect]Center/";
        private const string ButtonSkin = "[Script]CenterPanel/EquippedPageListPanel/[Rect]ApplyAndCancel/[Button]Apply/";
        private const string ButtonFrame = ButtonSkin + "[Image]buttonImage";
        private static Color Gold => UIColorManager.Manager.GetUIColor(UIColor.Default);
        private static readonly Color Paper = new Color(.95f, .91f, .83f);
        private static readonly Color Muted = new Color(.73f, .69f, .61f);
        private TMP_FontAsset bilingualFont;
        private TMP_FontAsset baseFont;

        private void BuildFloors()
        {
            var map = (UIMainPanel)controller.GetUIPanel(UIPanelType.Main);
            int i = 0;
            foreach (var native in map.SephirahFloors.Where(f => f && f.selectable).OrderByDescending(f => (int)f.sephirah))
            {
                var type = native.sephirah;
                if (floors.ContainsKey(type)) continue;
                bool unlocked = LibraryModel.Instance.IsOpenedSephirah(type);
                var rect = Box(content, type.ToString(), 126, 130 + i++ * 88, 363, 82);
                var banner = Box(rect, "Banner", 0, 0, 345, 96);
                banner.pivot = banner.anchorMin = banner.anchorMax = new Vector2(.5f, .5f);
                banner.anchoredPosition = Vector2.zero;
                banner.localScale = new Vector3(.76f, .76f, 1);
                var source = type == SephirahType.Keter && native.leftSelectable ? native.leftSelectable : native.selectable;
                // Copy just the map artwork. The original selectables and event triggers
                // navigate away from our menu, and the story markers execute map events.
                foreach (RectTransform part in source.transform)
                {
                    if (part.name == "Mask" || part.name.StartsWith("Sephirah", StringComparison.Ordinal) || part.name == "Icon")
                    {
                        var layer = CopyMapLayer(part, banner);
                        if (part.name == "Icon" && unlocked)
                        {
                            var icon = layer.GetComponent<Image>();
                            icon.sprite = UISpriteDataManager.instance._floorIconSet[(int)type].icon;
                            icon.color = Color.white;
                        }
                    }
                }
                var group = rect.gameObject.AddComponent<CanvasGroup>();
                floors.Add(type, group);
                var hit = rect.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var select = rect.gameObject.AddComponent<Button>();
                select.targetGraphic = hit;
                select.interactable = unlocked;
                select.onClick.AddListener(() =>
                {
                    if (NativeDialogOpen()) return;
                    UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
                    floor = type;
                    ShowFloor(false);
                });
                group.alpha = unlocked ? .78f : .18f;
            }
            if (!LibraryModel.Instance.IsOpenedSephirah(floor) || !floors.ContainsKey(floor))
                floor = floors.Keys.First(LibraryModel.Instance.IsOpenedSephirah);
        }

        private static RectTransform CopyMapLayer(RectTransform source, Transform parent)
        {
            var dest = (RectTransform)new GameObject(source.name, typeof(RectTransform)).transform;
            dest.SetParent(parent, false);
            dest.anchorMin = source.anchorMin;
            dest.anchorMax = source.anchorMax;
            dest.pivot = source.pivot;
            dest.sizeDelta = source.sizeDelta;
            dest.anchoredPosition = source.anchoredPosition;
            dest.localRotation = source.localRotation;
            dest.localScale = source.localScale;
            var graphic = source.GetComponent<Image>();
            if (graphic)
            {
                var image = dest.gameObject.AddComponent<Image>();
                image.sprite = graphic.sprite;
                image.preserveAspect = graphic.preserveAspect;
                image.type = graphic.type;
                image.color = graphic.color;
                image.raycastTarget = false;
            }
            var mask = source.GetComponent<Mask>();
            if (mask) dest.gameObject.AddComponent<Mask>().showMaskGraphic = mask.showMaskGraphic;
            foreach (RectTransform child in source) CopyMapLayer(child, dest);
            return dest;
        }

        private void BuildPortraits()
        {
            var library = controller.GetUIPanel(UIPanelType.CharacterList_Right);
            var template = library.GetComponentInChildren<UICharacterSlot>(true);
            for (int i = 0; i < portraits.Length; i++)
            {
                var slot = Instantiate(template, content, false);
                var rect = (RectTransform)slot.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(.5f, .5f);
                float offsetX = (i - (portraits.Length - 1) / 2f) * 137f;
                rect.anchoredPosition = new Vector2(PortraitRowCenterX + offsetX, -241);
                rect.localScale = new Vector3(1.21f, 1.21f, 1);
                foreach (var graphic in slot.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
                foreach (var trigger in slot.GetComponentsInChildren<EventTrigger>(true)) trigger.enabled = false;
                var tutorial = rect.Find("[Image]TutorialhighlightFrame");
                if (tutorial) tutorial.gameObject.SetActive(false);
                portraits[i] = slot;
            }
        }

        private void ShowFloor(bool equipmentChanged)
        {
            floorTitle.text = FloorName(floor);
            foreach (var pair in floors)
            {
                bool unlocked = LibraryModel.Instance.IsOpenedSephirah(pair.Key);
                pair.Value.alpha = pair.Key == floor ? 1f : unlocked ? .70f : .18f;
            }
            var units = LibraryModel.Instance.GetFloor(floor).GetUnitDataList();
            var renderer = SingletonBehavior<UI.UICharacterRenderer>.Instance;
            var tint = floor == SephirahType.Binah ? UIColorManager.Manager.GetSephirahGlowColor(floor)
                : UIColorManager.Manager.GetSephirahColor(floor);
            for (int i = 0; i < portraits.Length; i++)
            {
                var slot = portraits[i];
                slot.gameObject.SetActive(true);
                if (i < units.Count)
                {
                    // These are the same five renderer indices as CharacterList_Right.
                    // The library refreshes them on re-entering its phase.
                    renderer.SetCharacter(units[i], i + 5, equipmentChanged);
                    slot.SetSlot(units[i], tint);
                }
                else slot.SetDisabledSlot();
                slot.SetOriginalFrameColor(tint);
                slot.SetOverallColor(tint);
                slot.SetClickable(false);
                slot.Selectable.enabled = false;
            }
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        private Image Skin(Transform parent, string path, float x, float y, float w, float h)
        {
            var source = skin.Find(path).GetComponent<Image>();
            var image = Box(parent, source.name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = source.sprite;
            image.type = source.type;
            image.color = source.color;
            image.raycastTarget = false;
            return image;
        }

        private void Section(Transform parent, float x, float y, float w, float h)
        {
            Skin(parent, RowSkin + "Image", x + 5, y + 3, w - 10, h - 6);
            Skin(parent, RowSkin + "[Image]CenterFrame", x, y, w, h);
        }

        private TextMeshProUGUI Label(Transform parent, string value, float x, float y, float w, float h,
            float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var label = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.rectTransform.sizeDelta = new Vector2(w, h);
            SingletonBehavior<LocalizedFontSetter>.Instance.SetLocalizedFont(label, FontType.FONT_BODY);
            AddJapaneseFallback(label);
            label.text = value;
            label.richText = false;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * .73f;
            label.enableAutoSizing = true;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = align;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        // A Japanese preset name must still be readable after switching the UI to English.
        // Give this menu its own fallback list without modifying the game's shared font.
        private void AddJapaneseFallback(TextMeshProUGUI label)
        {
            var primary = label.font;
            if (primary != baseFont)
            {
                baseFont = primary;
                if (bilingualFont) Destroy(bilingualFont);
                bilingualFont = null;
                var jp = typeof(LocalizedFontSetter).Field("jpFont_ShipporiMincho")?
                    .GetValue(SingletonBehavior<LocalizedFontSetter>.Instance) as TMP_FontAsset;
                if (primary && jp && primary != jp && primary.fallbackFontAssetTable?.Contains(jp) != true)
                {
                    bilingualFont = Instantiate(primary);
                    bilingualFont.atlasPopulationMode = AtlasPopulationMode.Static;
                    bilingualFont.fallbackFontAssetTable = primary.fallbackFontAssetTable == null
                        ? new List<TMP_FontAsset>() : new List<TMP_FontAsset>(primary.fallbackFontAssetTable);
                    bilingualFont.fallbackFontAssetTable.Add(jp);
                }
            }
            if (bilingualFont) label.font = bilingualFont;
        }

        private Button ActionButton(Transform parent, string caption, float x, float y, float w, float h, Action click)
        {
            var rect = Box(parent, caption, x, y, w, h);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var inner = Skin(rect, ButtonSkin + "Image", 0, 0, w, h);
            inner.color = new Color(.44f, .34f, .22f);
            var frame = Skin(rect, ButtonFrame, 0, -2, w, h + 4);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            var colors = button.colors;
            colors.normalColor = Gold;
            colors.highlightedColor = colors.selectedColor = new Color(1f, .96f, .70f);
            button.colors = colors;
            rect.gameObject.AddComponent<CanvasGroup>();
            Label(rect, caption, 10, 0, w - 20, h, h > 56 ? 27 : 24, Paper, TextAlignmentOptions.Center);
            button.onClick.AddListener(() =>
            {
                if (!button.IsInteractable() || NativeDialogOpen()) return;
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
                click();
            });
            return button;
        }

        private static void SetEnabled(Button button, bool enabled)
        {
            button.interactable = enabled;
            button.GetComponent<CanvasGroup>().alpha = enabled ? 1f : .36f;
        }
    }
}
