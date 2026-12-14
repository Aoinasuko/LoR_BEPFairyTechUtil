using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BEPFTU.SwapLibrarian
{
    // The native portrait textures are reused as soon as the displayed floor changes.
    internal sealed class DragPreview
    {
        private static readonly Color Gold = new Color32(232, 186, 113, 255);
        private static readonly Color Highlight = new Color32(97, 242, 218, 255);
        private readonly Canvas canvas;
        private readonly Image border;
        private readonly float rosterBottom;
        private readonly Image floor;
        private readonly RectTransform name;
        private readonly TextMeshProUGUI destination;
        private readonly Image destinationFloor;
        private readonly RenderTexture snapshot;

        internal DragPreview(UICharacterSlot slot)
        {
            // A separate overlay follows the pointer above both the floor map and
            // the roster. No GraphicRaycaster, so it can never become a drop target.
            canvas = new GameObject("SwapLibrarian", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            canvas.scaleFactor = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            var rect = (RectTransform)slot.Selectable.transform;
            var bottom = rect.TransformPoint(new Vector2(rect.rect.center.x, rect.rect.yMin));
            rosterBottom = RectTransformUtility.WorldToScreenPoint(rect.GetComponentInParent<GraphicRaycaster>().eventCamera, bottom).y;
            border = Add<Image>(canvas.transform, "Frame", 0, 0, 264, 96);
            var body = Add<Image>(border.transform, "Body", 0, 0, 260, 92);
            body.color = new Color32(17, 14, 14, 246);
            var portrait = slot.GetComponentInChildren<RawImage>();
            if (portrait && portrait.texture)
            {
                snapshot = RenderTexture.GetTemporary(192, 384, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(portrait.texture, snapshot);
                var image = Add<RawImage>(body.transform, "Portrait", -85, 0, 90, 90);
                // The render camera leaves space above and below the librarian.
                // Crop around the centre at the same aspect ratio as the original slot.
                var size = portrait.rectTransform.rect.size;
                var uv = portrait.uvRect;
                var crop = Vector2.Scale(uv.size, new Vector2(.55f * size.y / size.x, .55f));
                image.uvRect = new Rect(uv.center - crop * .5f, crop);
                image.texture = snapshot;
            }
            floor = Add<Image>(body.transform, "Floor", -20, 0, 54, 54);
            floor.sprite = Icon(slot._unitData);
            floor.enabled = floor.sprite != null;
            destinationFloor = Add<Image>(body.transform, "TargetFloor", -20, -20, 54, 54);
            var label = Label(body.transform, "Name");
            label.text = slot._unitData.name;
            name = label.rectTransform;
            destination = Label(body.transform, "Target");
            destination.color = Highlight;
            destination.rectTransform.anchoredPosition = new Vector2(61, -20);
        }

        private static Sprite Icon(UnitDataModel unit)
        {
            var icons = UISpriteDataManager.instance._floorIconSet;
            int index = (int)unit.OwnerSephirah;
            return index >= 0 && index < icons.Length ? icons[index].icon : null;
        }

        private static T Add<T>(Transform parent, string id, float x, float y, int w, int h) where T : Graphic
        {
            var rect = new GameObject(id, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            var graphic = rect.gameObject.AddComponent<T>();
            graphic.raycastTarget = false;
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return graphic;
        }

        private static TextMeshProUGUI Label(Transform parent, string id)
        {
            var label = Add<TextMeshProUGUI>(parent, id, 61, 0, 126, 34);
            SingletonBehavior<LocalizedFontSetter>.Instance.SetLocalizedFont(label, FontType.FONT_BODY);
            label.richText = label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = label.fontSizeMax = 23;
            label.fontSizeMin = 14;
            label.enableAutoSizing = true;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        internal void Move(Vector2 point, UnitDataModel target)
        {
            float scale = canvas.scaleFactor;
            point.x = Mathf.Clamp(point.x, 136 * scale, Screen.width - 136 * scale);
            point.y += (point.y < 128 * scale ? 74 : -74) * scale;
            if (point.x > Screen.width - 670 * scale)
                point.y = Mathf.Min(point.y, rosterBottom - 62 * scale);
            border.rectTransform.position = point;
            border.color = target == null ? Gold : Highlight;
            floor.rectTransform.anchoredPosition = new Vector2(-20, target == null ? 0 : 20);
            name.anchoredPosition = new Vector2(61, target == null ? 0 : 20);
            destinationFloor.sprite = target != null ? Icon(target) : null;
            destinationFloor.enabled = destinationFloor.sprite != null;
            destination.text = target?.name ?? "";
        }

        internal void Close()
        {
            if (canvas) Object.Destroy(canvas.gameObject);
            if (snapshot) RenderTexture.ReleaseTemporary(snapshot);
        }
    }
}
