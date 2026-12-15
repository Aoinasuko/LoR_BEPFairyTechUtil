using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.FavoriteFolder
{
    // Reuse the native slot's position, masking, selectable and scrolling.
    internal sealed class CombatTile : MonoBehaviour, IPointerDownHandler, IPointerClickHandler,
        IPointerEnterHandler, IPointerExitHandler, IScrollHandler
    {
        private static readonly Color Gold = new Color32(232, 186, 113, 255);
        private static readonly Color Teal = new Color32(91, 239, 220, 255);
        private static readonly Color Ink = new Color32(18, 15, 14, 255);
        private const string Node = "FavoriteFolder.Combat";
        private const string Badge = "FavoriteFolder.Number";
        private Image frame, tab, face;
        private TextMeshProUGUI index, title, count;
        private RectTransform arrow;
        private UIInvenCardListScroll list;
        private int number;
        private bool expanded;

        internal static void Bind(UIInvenCardListScroll owner, UIInvenCardSlot slot, int header, int total, bool open)
        {
            var root = (RectTransform)slot.transform;
            var tile = root.Find(Node);
            var badge = root.Find(Badge);
            if (tile) tile.gameObject.SetActive(header != 0);
            if (badge) badge.gameObject.SetActive(false);
            if (header == 0)
            {
                int member = Favorites.Folder(slot.CardModel);
                if (member == 0) return;
                if (!badge)
                {
                    badge = Block(root, Badge, 30, -58, 22, 18, Gold).rectTransform;
                    Label(badge, "Index", 0, 0, 22, 18, 14, Ink);
                }
                badge.GetComponentInChildren<TextMeshProUGUI>(true).text = member.ToString("00");
                badge.gameObject.SetActive(true);
                return;
            }

            if (owner.currentOverSlot == slot) slot.OnPointerExit((PointerEventData)null);
            slot.SetEmpty();
            if (slot.cg_EmptyFrameRoot) slot.cg_EmptyFrameRoot.alpha = 0f;
            if (!tile)
            {
                // Match the native selectable inside the 115 x 180 cell. The setup
                // panel can bind cards before the layout has sized the slot.
                tile = Block(root, Node, -11.7f, 5.4f, 146, 238, Gold).rectTransform;
                tile.localScale = Vector3.one * .64f;
                tile.gameObject.AddComponent<CombatTile>().Build();
            }
            tile.GetComponent<CombatTile>().Show(owner, header, total, open);
        }

        private void Build()
        {
            frame = GetComponent<Image>();
            frame.raycastTarget = true;
            Block(transform, "Body", 0, 0, 142, 234, Ink);
            Block(transform, "Inset", 0, 0, 132, 224, new Color32(87, 67, 45, 255));
            Block(transform, "Paper", 0, 0, 128, 220, new Color32(32, 26, 22, 255));
            tab = Block(transform, "Tab", -23, 88, 44, 12, Gold);
            face = Block(transform, "Folder", 0, 54, 90, 62, Gold);
            Block(transform, "Cover", 0, 52, 84, 52, Ink);
            index = Label(transform, "Index", 0, 54, 80, 50, 39, Gold);
            title = Label(transform, "Title", 0, -18, 121, 73, 24, new Color32(250, 238, 218, 255));
            Block(transform, "Rule", 0, -64, 106, 2, Gold);
            arrow = Block(transform, "Disclosure", -37, -87, 1, 1, Color.clear).rectTransform;
            Block(arrow, "Stroke", 0, 4, 12, 3, Gold).transform.localRotation = Quaternion.Euler(0, 0, -45);
            Block(arrow, "Stroke", 0, -4, 12, 3, Gold).transform.localRotation = Quaternion.Euler(0, 0, 45);
            count = Label(transform, "Count", 11, -87, 84, 32, 21, Gold);
            count.enableWordWrapping = false;
            count.fontSizeMin = 11;
        }

        private void Show(UIInvenCardListScroll owner, int header, int total, bool open)
        {
            list = owner;
            number = header;
            expanded = open;
            index.text = number.ToString("00");
            string text = Favorites.Name(number);
            title.text = text.Length == 0 ? Favorites.DefaultName : text;
            title.enableWordWrapping = title.text.Length > 7;
            count.text = Favorites.Japanese ? total + " 種" : total + (total == 1 ? " page" : " pages");
            arrow.localRotation = Quaternion.Euler(0, 0, open ? -90 : 0);
            Tint(false);
        }

        private void Tint(bool hover)
        {
            frame.color = tab.color = face.color = index.color = hover ? Color.white : expanded ? Teal : Gold;
        }

        private static Image Block(Transform parent, string id, float x, float y, float w, float h, Color color)
        {
            var image = new GameObject(id, typeof(RectTransform)).AddComponent<Image>();
            image.gameObject.layer = parent.gameObject.layer;
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = new Vector2(x, y);
            image.rectTransform.sizeDelta = new Vector2(w, h);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string id, float x, float y, float w, float h,
            float size, Color color)
        {
            var label = new GameObject(id, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.gameObject.layer = parent.gameObject.layer;
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.anchoredPosition = new Vector2(x, y);
            label.rectTransform.sizeDelta = new Vector2(w, h);
            SingletonBehavior<LocalizedFontSetter>.Instance.SetLocalizedFont(label, FontType.FONT_BODY);
            label.richText = label.parseCtrlCharacters = label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = 14;
            label.enableAutoSizing = true;
            label.color = color;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        internal void Toggle() => CombatPages.Toggle(list, number);
        public void OnPointerDown(PointerEventData data) { }
        public void OnPointerClick(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) Toggle();
        }
        public void OnPointerEnter(PointerEventData data) => Tint(true);
        public void OnPointerExit(PointerEventData data) => Tint(false);
        public void OnScroll(PointerEventData data) => list.OnScroll((BaseEventData)data);
    }
}
