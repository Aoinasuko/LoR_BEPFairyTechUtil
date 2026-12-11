using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal static class NativePageWidgets
    {
        internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        internal static Image Skin(Transform skin, Transform parent, string path, float x, float y, float w, float h)
        {
            var source = skin.Find(path).GetComponent<Image>();
            var copy = Box(parent, source.name, x, y, w, h).gameObject.AddComponent<Image>();
            copy.sprite = source.sprite;
            copy.type = source.type;
            copy.color = source.color;
            copy.material = source.material;
            copy.raycastTarget = false;
            return copy;
        }

        internal static UIEquipDeckCardSlot CardFace(UIEquipDeckCardSlot template, Transform parent,
            float centerX, float centerY, float scale)
        {
            var slot = Object.Instantiate(template, parent, false);
            var rect = (RectTransform)slot.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(128, 188);
            rect.localScale = new Vector3(scale, scale, 1);
            // The native artwork's pivot child is offset from the slot's layout rectangle.
            rect.anchoredPosition = new Vector2(centerX + 7.8f * scale, -centerY - 11.5f * scale);
            slot.SetActiveSlot(true);
            foreach (var graphic in slot.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            if (slot.selectable != null) slot.selectable.gameObject.SetActive(false);
            slot.gameObject.SetActive(true);
            return slot;
        }

        internal static TextMeshProUGUI Label(TMP_FontAsset font, Transform parent, string value, float x, float y, float w, float h,
            float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var text = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            // TMP initializes a new component with its own default rectangle.
            text.rectTransform.sizeDelta = new Vector2(w, h);
            text.font = font;
            text.richText = false;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.enableWordWrapping = true;
            text.raycastTarget = false;
            return text;
        }
    }
}
