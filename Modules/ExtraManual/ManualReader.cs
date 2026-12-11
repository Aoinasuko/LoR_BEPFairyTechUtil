using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPExMenu
{
    internal sealed class ManualReader : MonoBehaviour
    {
        private RectTransform sheet;
        private TextMeshProUGUI title, body, counter;
        private TextMeshProUGUI fontSource;
        private Image illustration;
        private RectTransform textViewport;
        private ScrollRect textScroll;
        private Button previous, next;
        private ManualEntry entry;
        private int page;

        internal static ManualReader Create(UIManualScreenPage screen, TextMeshProUGUI font)
        {
            // Use the same transforms as the game's screenshot so the text and art fit its frame at every resolution.
            var root = CopyRect((RectTransform)screen.transform, screen.transform.parent, "BEPManualReader");
            var reader = root.gameObject.AddComponent<ManualReader>();
            reader.fontSource = font;
            reader.sheet = CopyRect(screen.img_screenShot.rectTransform, root, "Sheet");
            // Newly added TMP components apply default size and raycast settings during Awake.
            // Build in the open manual, then hide the completed page before the frame is rendered.
            reader.Build();
            root.gameObject.SetActive(false);
            return reader;
        }

        private void Build()
        {
            var background = sheet.gameObject.AddComponent<Image>();
            background.color = new Color(.027f, .023f, .021f, .97f);
            title = Label(sheet, "Heading", 40, TextAlignmentOptions.MidlineLeft);
            Stretch(title.rectTransform, 0, .895f, .71f, .99f, 44, 0, -8, 0);
            title.color = UIManualPopup.instance.clickColor;

            var rule = NewRect(sheet, "Rule");
            Stretch(rule, 0, .89f, 1, .89f, 44, 0, -44, 2);
            rule.gameObject.AddComponent<Image>().color = new Color(.62f, .47f, .28f, .65f);

            illustration = NewRect(sheet, "Illustration").gameObject.AddComponent<Image>();
            illustration.preserveAspect = true;
            illustration.raycastTarget = false;
            Stretch(illustration.rectTransform, 0, .225f, 1, .89f, 32, 5, -32, -10);

            textViewport = NewRect(sheet, "TextViewport");
            textViewport.gameObject.AddComponent<RectMask2D>();
            var hit = textViewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            textScroll = textViewport.gameObject.AddComponent<ScrollRect>();
            textScroll.horizontal = false;
            textScroll.viewport = textViewport;
            textScroll.scrollSensitivity = 46;
            textScroll.movementType = ScrollRect.MovementType.Clamped;
            body = Label(textViewport, "Text", 30, TextAlignmentOptions.TopLeft);
            body.enableAutoSizing = false;
            body.enableWordWrapping = true;
            body.rectTransform.anchorMin = new Vector2(0, 1);
            body.rectTransform.anchorMax = Vector2.one;
            body.rectTransform.pivot = new Vector2(.5f, 1);
            body.rectTransform.sizeDelta = Vector2.zero;
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            textScroll.content = body.rectTransform;

            previous = PageButton("Previous", .68f, .79f, -1);
            next = PageButton("Next", .88f, .99f, 1);
            counter = Label(sheet, "PageNumber", 28, TextAlignmentOptions.Center);
            Stretch(counter.rectTransform, .79f, .90f, .88f, .98f);
        }

        private Button PageButton(string name, float left, float right, int direction)
        {
            var region = NewRect(sheet, name);
            Stretch(region, left, .90f, right, .98f);
            region.gameObject.AddComponent<Image>().color = Color.clear;
            var caption = Label(region, "Label", 29, TextAlignmentOptions.Center);
            Stretch(caption.rectTransform, 0, 0, 1, 1);
            var button = region.gameObject.AddComponent<Button>();
            button.targetGraphic = caption;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => Turn(direction));
            return button;
        }

        internal void Open(ManualEntry item)
        {
            entry = item;
            page = 0;
            gameObject.SetActive(true);
            Draw();
        }

        internal void Hide()
        {
            gameObject.SetActive(false);
            illustration.sprite = null;
            entry = null;
        }

        internal void Turn(int direction)
        {
            if (entry == null || !isActiveAndEnabled) return;
            int target = page + direction;
            if (target < 0 || target >= entry.Pages.Count) return;
            page = target;
            Draw();
            UISoundManager.instance.PlayEffectSound(UISoundType.Card_Over);
        }

        private void Draw()
        {
            var data = entry?.Pages[page];
            var sprite = data?.Image;
            title.text = entry?.Title ?? "B.E.P Mods";
            illustration.sprite = sprite;
            illustration.gameObject.SetActive(sprite != null);
            Stretch(textViewport, 0, .015f, 1, sprite != null ? .22f : .87f, 55, 10, -55, -8);
            body.text = data?.Text ?? ExText.Get("ManualEmpty");
            body.rectTransform.anchoredPosition = Vector2.zero;
            textScroll.StopMovement();
            int count = entry?.Pages.Count ?? 0;
            previous.gameObject.SetActive(count > 1 && page > 0);
            next.gameObject.SetActive(count > 1 && page + 1 < count);
            previous.GetComponentInChildren<TextMeshProUGUI>(true).text = "‹ " + ExText.Get("Previous");
            next.GetComponentInChildren<TextMeshProUGUI>(true).text = ExText.Get("Next") + " ›";
            counter.text = count > 1 ? (page + 1) + " / " + count : string.Empty;
        }

        private TextMeshProUGUI Label(Transform parent, string name, float size, TextAlignmentOptions align)
        {
            var label = NewRect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = fontSource.font;
            label.fontSharedMaterial = fontSource.fontSharedMaterial;
            label.color = UIManualPopup.instance.defaultcolor;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * .65f;
            label.enableAutoSizing = true;
            label.richText = false;
            label.raycastTarget = false;
            label.alignment = align;
            return label;
        }

        internal static RectTransform NewRect(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        internal static RectTransform CopyRect(RectTransform from, Transform parent, string name)
        {
            var rect = NewRect(parent, name);
            rect.anchorMin = from.anchorMin;
            rect.anchorMax = from.anchorMax;
            rect.pivot = from.pivot;
            rect.sizeDelta = from.sizeDelta;
            rect.anchoredPosition3D = from.anchoredPosition3D;
            rect.localScale = from.localScale;
            rect.localRotation = from.localRotation;
            return rect;
        }

        private static void Stretch(RectTransform rect, float x1, float y1, float x2, float y2,
            float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rect.anchorMin = new Vector2(x1, y1);
            rect.anchorMax = new Vector2(x2, y2);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(right, top);
        }
    }
}
