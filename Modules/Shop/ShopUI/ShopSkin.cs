using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPLibraryShop
{
    internal static class ShopSkin
    {
        internal const string ButtonFrame = "[Script]CenterPanel/EquippedPageListPanel/[Rect]ApplyAndCancel/[Button]Apply/[Image]buttonImage";
        internal const string TitleBand = "[Rect]LeftPanel/[Rect]Frames/[Mask]Image/[Image]TitleBg";
        internal const string PanelFrame = "[Rect]LeftPanel/[Rect]Frames/[Rect]Lower/[Image]CenterFrame";
        internal const string ShelfLine = "[Script]RightPanel/[Image]Frame";
        private const string InputFrame = "[Script]RightPanel/[Rect]PassiveBookListPanel/PassiveDetailFilterPanel/[Rect]CG/[Layout]Filters/[Script]PassiveSearchFilter/InputField (TMP)";
        internal static Color Gold => UIColorManager.Manager.GetUIColor(UIColor.Default);
        internal static readonly Color Paper = new Color32(241, 228, 205, 255);

        internal static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        internal static Image Skin(Transform parent, string path, float x, float y, float w, float h)
        {
            var native = UIPassiveSuccessionPopup.Instance.transform.Find(path).GetComponent<Image>();
            var image = Box(parent, native.name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = native.sprite;
            image.type = native.type;
            image.material = native.material;
            image.color = native.color;
            image.raycastTarget = false;
            return image;
        }

        internal static TextMeshProUGUI Label(Transform parent, string value, float x, float y, float w, float h,
            float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var text = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            text.rectTransform.sizeDelta = new Vector2(w, h);
            SingletonBehavior<LocalizedFontSetter>.Instance.SetLocalizedFont(text, FontType.FONT_BODY);
            text.text = value;
            text.color = color;
            text.alignment = align;
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = size * .72f;
            text.enableAutoSizing = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = false;
            text.raycastTarget = false;
            return text;
        }

        internal static Button Action(Transform parent, string name, string text, float x, float y, float w, float h,
            UnityEngine.Events.UnityAction action, out TextMeshProUGUI label)
        {
            var rect = Box(parent, name, x, y, w, h);
            rect.gameObject.AddComponent<Image>().color = Color.clear;
            var button = rect.gameObject.AddComponent<Button>();
            var frame = Skin(rect, ButtonFrame, 0, 0, w, h);
            frame.color = Color.white;
            button.targetGraphic = frame;
            var colors = button.colors;
            colors.normalColor = Gold;
            colors.highlightedColor = colors.selectedColor = new Color32(255, 237, 168, 255);
            colors.disabledColor = new Color32(90, 82, 68, 255);
            button.colors = colors;
            button.onClick.AddListener(action);
            label = Label(rect, text, 10, 0, w - 20, h, 26, Paper);
            return button;
        }

        // Call on an inactive rect so TMP has its references before OnEnable.
        internal static TMP_InputField TextField(RectTransform rect, float left, float right, TextAlignmentOptions alignment)
        {
            float w = rect.rect.width, h = rect.rect.height;
            var frame = Skin(rect, InputFrame, 0, 0, w, h);
            frame.raycastTarget = true;
            var underline = Box(rect, "Underline", 0, h - 3, w, 2).gameObject.AddComponent<Image>();
            underline.color = Gold;
            underline.raycastTarget = false;
            var area = Box(rect, "Text Area", left, 2, w - left - right, h - 5);
            area.gameObject.AddComponent<RectMask2D>();
            var text = Label(area, "", 0, 0, area.rect.width, area.rect.height, 24, Paper, alignment);
            text.enableWordWrapping = false;
            text.enableAutoSizing = false;
            text.overflowMode = TextOverflowModes.Overflow;
            var field = rect.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = frame;
            field.textViewport = area;
            field.textComponent = text;
            field.fontAsset = text.font;
            field.pointSize = 24;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.richText = false;
            field.restoreOriginalTextOnEscape = false;
            return field;
        }

        internal static ScrollRect VerticalScroll(RectTransform viewport, RectTransform content, RectTransform track)
        {
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 70;

            track.gameObject.AddComponent<Image>().color = new Color32(52, 42, 30, 240);
            var handle = Box(track, "Handle", 0, 0, 0, 0);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            handle.offsetMin = handle.offsetMax = Vector2.zero;
            var image = handle.gameObject.AddComponent<Image>();
            image.color = Gold;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = image;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        internal static void Retire(GameObject child)
        {
            if (!child) return;
            child.SetActive(false);
            Object.Destroy(child);
        }
    }
}
