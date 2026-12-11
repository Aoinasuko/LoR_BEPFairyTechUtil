using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPLibraryShop
{
    internal sealed class AccessoryHoverPopup : MonoBehaviour
    {
        private static readonly Vector2 DetailSize = new Vector2(448, 342);
        private static AccessoryHoverPopup current;
        private RectTransform owner, detail;
        private Canvas layer;
        private Camera ownerCamera;
        private PointerEventData pointer;
        private bool placeOnLeft;

        internal static AccessoryHoverPopup Show(RectTransform owner, AccessoryDef accessory,
            PointerEventData pointer, string name)
        {
            if (current != null) current.Hide();
            var root = new GameObject("BEPLibraryShop.HoverCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            var layer = root.GetComponent<Canvas>();
            layer.renderMode = RenderMode.ScreenSpaceOverlay;
            layer.sortingOrder = short.MaxValue;
            var ownerCanvas = owner.GetComponentInParent<Canvas>().rootCanvas;
            layer.targetDisplay = ownerCanvas.targetDisplay;
            layer.additionalShaderChannels = ownerCanvas.additionalShaderChannels;
            var group = root.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var detail = AccessoryVisual.Child(root.transform, name);
            detail.anchorMin = detail.anchorMax = Vector2.zero;
            detail.sizeDelta = DetailSize;
            var popup = detail.gameObject.AddComponent<AccessoryHoverPopup>();
            popup.owner = owner;
            popup.detail = detail;
            popup.layer = layer;
            popup.ownerCamera = pointer?.enterEventCamera;
            if (popup.ownerCamera == null && ownerCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                popup.ownerCamera = ownerCanvas.worldCamera;
            popup.pointer = pointer;
            try
            {
                AccessoryVisual.Detail(detail, accessory);
                popup.Place(pointer?.position ?? popup.OwnerCenter());
                current = popup;
                return popup;
            }
            catch
            {
                popup.Hide();
                throw;
            }
        }

        private Vector2 OwnerCenter() =>
            RectTransformUtility.WorldToScreenPoint(ownerCamera, owner.TransformPoint(owner.rect.center));

        private void LateUpdate()
        {
            if (owner == null || !owner.gameObject.activeInHierarchy)
            {
                Hide();
                return;
            }
            if (pointer == null) Place(OwnerCenter());
            else
            {
                var module = EventSystem.current?.currentInputModule;
                // The active input module can supply a virtual pointer. Touch positions
                // are maintained on the original event instead of the mouse input.
                Place(pointer.pointerId < 0 && module != null ? module.input.mousePosition : pointer.position);
            }
        }

        private void Place(Vector2 point)
        {
            var screen = layer.pixelRect;
            var view = ownerCamera != null ? ownerCamera.pixelRect : screen;
            float scale = Mathf.Min(view.width / 1920f, view.height / 1080f);
            float margin = 8 * scale, gap = 18 * scale;
            var size = DetailSize * scale;
            float leftSpace = point.x - view.xMin - margin;
            float rightSpace = view.xMax - margin - point.x;
            if (rightSpace < size.x + gap) placeOnLeft = true;
            else if (leftSpace < size.x + gap) placeOnLeft = false;
            float x = point.x + (placeOnLeft ? -1 : 1) * (gap + size.x * .5f);
            float y = point.y - size.y * .25f;
            x = Mathf.Clamp(x, view.xMin + size.x * .5f + margin, view.xMax - size.x * .5f - margin);
            y = Mathf.Clamp(y, view.yMin + size.y * .5f + margin, view.yMax - size.y * .5f - margin);
            detail.localScale = new Vector3(scale, scale, 1);
            detail.anchoredPosition = new Vector2(x - screen.xMin, y - screen.yMin);
        }

        internal void Hide()
        {
            if (current == this) current = null;
            if (layer == null) return;
            layer.gameObject.SetActive(false);
            Destroy(layer.gameObject);
        }
    }
}
