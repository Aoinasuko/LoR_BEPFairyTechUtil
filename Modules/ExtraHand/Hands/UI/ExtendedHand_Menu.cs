using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class ExtendedHand_Menu : MonoBehaviour
    {
        private const float HexWidth = 64f, HexHeight = HexWidth * .8660254f;
        // Flat-top hexagons meet on a sloping edge at (3/4 width, 1/2 height).
        // A small gap keeps their outlines distinct.
        private const float StepX = HexWidth * .75f + 2.5f, StepY = HexHeight * .5f + 2.5f;
        private const int VisibleRows = 5;
        private static readonly Color Gold = new Color(0.94f, 0.78f, 0.48f);
        private static readonly Color Ink = new Color(0.075f, 0.065f, 0.065f, 0.97f);
        private readonly Vector3[] corners = new Vector3[4];
        private RectTransform root, egoRect, panel, content, pager;
        private ScrollRect scroll;
        private Image expand;
        private TextMeshProUGUI pageNumber;
        private TextMeshProUGUI typography;
        private Action<ExtendedHand_Definition> choose;
        private Action<int> shift;
        private List<ExtendedHand_Definition> choices;
        private List<int> counts;
        private ExtendedHand_Definition selected;
        private bool egoActive;
        private int normalCount;

        internal static ExtendedHand_Menu Create(Toggle ego, TextMeshProUGUI typography,
            Action<ExtendedHand_Definition> choose, Action<int> shift)
        {
            var container = Rect("BEP Extended Hands", (RectTransform)ego.transform.parent);
            var menu = container.gameObject.AddComponent<ExtendedHand_Menu>();
            menu.root = container;
            menu.egoRect = (RectTransform)ego.transform;
            menu.typography = typography;
            menu.choose = choose;
            menu.shift = shift;
            menu.Build();
            return menu;
        }

        private void Build()
        {
            root.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var trigger = Rect("Expand", root, HexWidth, HexHeight);
            expand = HexButton(trigger, ExtendedHand_Catalog.MenuIcon, () =>
            {
                if (panel.gameObject.activeSelf) Collapse();
                else
                {
                    panel.gameObject.SetActive(true);
                    DrawRows();
                    scroll.verticalNormalizedPosition = 0f;
                }
            });

            panel = Rect("Hand types", root, HexWidth + StepX, HexHeight);
            var viewport = Rect("Viewport", panel);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Rect("Content", viewport);
            content.anchorMin = Vector2.zero;
            content.anchorMax = new Vector2(1f, 0f);
            content.pivot = new Vector2(.5f, 0f);
            scroll = panel.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = StepY;
            Collapse();

            pager = Rect("Hand pages", root, 132f, 38f);
            pager.gameObject.AddComponent<Image>().color = Ink;
            AddArrow(-1, "‹");
            AddArrow(1, "›");
            pageNumber = Label("Page number", pager, "", 20f);
            pageNumber.rectTransform.sizeDelta = new Vector2(56f, 38f);
            trigger.SetAsLastSibling();
        }

        private static Image HexButton(RectTransform rect, Sprite glyph, Action click)
        {
            var frame = Rect("Frame", rect, HexWidth, HexHeight).gameObject.AddComponent<ExtendedHand_Frame>();
            frame.sprite = ExtendedHand_Catalog.FrameIcon;
            var icon = Rect("Icon", rect, 34f, 34f).gameObject.AddComponent<Image>();
            icon.sprite = glyph;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Button(rect, frame, click);
            return frame;
        }

        private void AddArrow(int direction, string glyph)
        {
            var rect = Rect(direction < 0 ? "Previous pages" : "Next pages", pager, 38f, 38f);
            rect.anchoredPosition = new Vector2(direction * 46f, 0f);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = new Color(.23f, .2f, .16f);
            Button(rect, background, () => shift(direction));
            var arrow = Label("Arrow", rect, glyph, 28f);
            Stretch(arrow.rectTransform);
        }

        internal void Show(List<ExtendedHand_Definition> types, List<int> sizes, ExtendedHand_Definition current,
            bool egoOn, int normalHandCount, int page, int pages)
        {
            choices = types;
            counts = sizes;
            selected = current;
            egoActive = egoOn;
            normalCount = normalHandCount;
            gameObject.SetActive(true);
            Layout();
            expand.color = current == null ? Color.white : Gold;
            pager.gameObject.SetActive(pages > 1);
            if (pages > 1) pageNumber.text = (page + 1) + "/" + pages;
            if (panel.gameObject.activeSelf) DrawRows();
        }

        private void Layout()
        {
            // The native toggle can be hidden on early floors. Its serialized transform
            // still supplies the correct location and canvas scale for our sibling.
            egoRect.GetWorldCorners(corners);
            var parent = root.parent;
            Vector3 bottom = parent.InverseTransformPoint(corners[0]);
            Vector3 top = parent.InverseTransformPoint(corners[2]);
            float size = Mathf.Max(1f, Mathf.Min(Mathf.Abs(top.x - bottom.x), Mathf.Abs(top.y - bottom.y)) * .64f);
            root.localPosition = new Vector3((bottom.x + top.x) / 2f, Mathf.Max(top.y, bottom.y) + size * .51f, bottom.z);
            root.localScale = Vector3.one * (size / HexWidth);
            var canvas = egoRect.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            bool left = RectTransformUtility.WorldToScreenPoint(camera, root.position).x > Screen.width * .5f;
            float side = left ? -1f : 1f;
            panel.pivot = Vector2.zero;
            panel.anchoredPosition = new Vector2(-HexWidth * .5f, StepY - HexHeight * .5f);
            pager.anchoredPosition = new Vector2(side * 104f, 0f);
            root.SetAsLastSibling();
        }

        private void DrawRows()
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var row = content.GetChild(i).gameObject;
                row.SetActive(false);
                Destroy(row);
            }
            int rowIndex = 0;
            for (int i = 0; i < choices.Count; i++)
                AddRow(choices[i], counts[i], rowIndex++);
            if ((selected != null || egoActive) && normalCount > 0)
                AddRow(null, normalCount, rowIndex++);
            panel.sizeDelta = new Vector2(HexWidth + StepX, StackHeight(Mathf.Min(VisibleRows, rowIndex)));
            content.sizeDelta = new Vector2(0f, StackHeight(rowIndex));
        }

        private static float StackHeight(int count) => count == 0 ? 0f : HexHeight + (count - 1) * StepY;

        private void AddRow(ExtendedHand_Definition type, int count, int index)
        {
            var rect = Rect(type?.Id ?? "Normal hand", content, HexWidth, HexHeight);
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.anchoredPosition = new Vector2(HexWidth * .5f + (index % 2 == 0 ? StepX : 0f),
                HexHeight * .5f + index * StepY);
            var frame = HexButton(rect, type == null ? ExtendedHand_Catalog.NormalIcon : type.Icon, () =>
            {
                Collapse();
                choose(type == selected ? null : type);
            });
            frame.color = type != null && type == selected ? Gold : Color.white;
            var number = Label("Count", rect, count.ToString(), 18f);
            number.rectTransform.anchorMin = number.rectTransform.anchorMax = new Vector2(1f, 0f);
            number.rectTransform.pivot = new Vector2(1f, 0f);
            number.rectTransform.sizeDelta = new Vector2(52f, 23f);
            number.rectTransform.anchoredPosition = new Vector2(-4f, 1f);
            number.alignment = TextAlignmentOptions.BottomRight;
            number.fontStyle = FontStyles.Bold;
            number.fontSharedMaterial = number.font.material;
            number.faceColor = new Color32(255, 246, 219, 255);
            number.outlineWidth = .19f;
            number.outlineColor = new Color32(19, 15, 13, 255);
        }

        internal void Collapse() => panel.gameObject.SetActive(false);

        internal void Hide()
        {
            Collapse();
            gameObject.SetActive(false);
        }

        private TextMeshProUGUI Label(string name, RectTransform parent, string value, float size)
        {
            var label = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = typography.font;
            label.fontSharedMaterial = typography.fontSharedMaterial;
            label.text = value;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = size * .72f;
            label.fontSizeMax = size;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            label.raycastTarget = false;
            return label;
        }

        private static void Button(RectTransform rect, Graphic image, Action action)
        {
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, .91f, .64f);
            colors.pressedColor = new Color(.80f, .64f, .4f);
            button.colors = colors;
            button.onClick.AddListener(() => action());
        }

        private static RectTransform Rect(string name, RectTransform parent, float width = 0f, float height = 0f)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static void Stretch(RectTransform rect, float padding = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * padding;
            rect.offsetMax = -Vector2.one * padding;
        }
    }
}
