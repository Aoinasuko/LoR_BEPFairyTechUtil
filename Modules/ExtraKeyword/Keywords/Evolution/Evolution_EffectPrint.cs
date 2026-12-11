using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class Evolution_EffectPrint
    {
        private readonly Sprite picture;
        private readonly bool preserveAspect;
        private readonly string name;
        private readonly TMP_FontAsset font;
        private readonly Color frame;
        private readonly Evolution_Region art, title;

        // A pooled hand that was activated this frame has no cached TMP draw order
        // or mask yet. Draw the original illustration and localized title as real
        // UI elements, with the same screen geometry as the native page.
        internal Evolution_EffectPrint(BattleDiceCardUI slot, Rect bounds)
        {
            var image = slot.img_artwork;
            picture = image.overrideSprite ?? image.sprite;
            preserveAspect = image.preserveAspect;
            name = slot.txt_cardName.text;
            font = slot.txt_cardName.font;
            frame = slot.CardModel.XmlData.IsEgo() ? UIColorManager.Manager.CardEgoCostColor :
                UIColorManager.Manager.GetCardRarityColor(slot.CardModel.GetRarity());
            art = new Evolution_Region(slot.transform, image.rectTransform, bounds);
            title = new Evolution_Region(slot.transform, slot.txt_cardName.rectTransform, bounds);
        }

        internal GameObject Draw(RectTransform parent)
        {
            var group = new GameObject("Original illustration and title", typeof(RectTransform));
            var area = (RectTransform)group.transform;
            area.SetParent(parent, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = area.offsetMax = Vector2.zero;
            if (picture != null)
            {
                var image = art.Add<Image>("Original illustration", area);
                image.sprite = picture;
                image.preserveAspect = preserveAspect;
            }
            var plate = title.Add<Image>("Original title ribbon", area);
            plate.color = Color.Lerp(Color.white, new Color(frame.r, frame.g, frame.b), 0.28f);
            var label = title.Add<TextMeshProUGUI>("Original page title", area);
            if (font != null) label.font = font;
            label.text = name;
            label.color = new Color(0.075f, 0.072f, 0.066f);
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.enableAutoSizing = true;
            label.fontSizeMin = 3f;
            label.fontSizeMax = 80f;
            return group;
        }

        private struct Evolution_Region
        {
            private readonly Vector2 center, halfSize;
            private readonly float angle;

            internal Evolution_Region(Transform slot, RectTransform element, Rect bounds)
            {
                var corners = new Vector3[4];
                element.GetWorldCorners(corners);
                Vector2 bottomLeft = slot.InverseTransformPoint(corners[0]);
                Vector2 topLeft = slot.InverseTransformPoint(corners[1]);
                Vector2 topRight = slot.InverseTransformPoint(corners[2]);
                Vector2 bottomRight = slot.InverseTransformPoint(corners[3]);
                var right = bottomRight - bottomLeft;
                center = Rect.PointToNormalized(bounds, (bottomLeft + topRight) * 0.5f);
                halfSize = new Vector2(right.magnitude / bounds.width,
                    (topLeft - bottomLeft).magnitude / bounds.height) * 0.5f;
                angle = Mathf.Atan2(right.y, right.x) * Mathf.Rad2Deg;
            }

            internal T Add<T>(string label, RectTransform parent) where T : MaskableGraphic
            {
                var item = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
                var rect = (RectTransform)item.transform;
                rect.SetParent(parent, false);
                rect.anchorMin = center - halfSize;
                rect.anchorMax = center + halfSize;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                rect.localRotation = Quaternion.Euler(0, 0, angle);
                var graphic = item.GetComponent<T>();
                graphic.raycastTarget = false;
                return graphic;
            }
        }
    }
}
