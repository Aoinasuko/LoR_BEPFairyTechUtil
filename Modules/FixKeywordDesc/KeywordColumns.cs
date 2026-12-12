using System;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.FixKeywordDesc
{
    // Keep the native rows as templates. Card views (and their child panels) are
    // pooled and can also be cloned while an expanded glossary is visible.
    internal sealed class KeywordColumns : MonoBehaviour
    {
        internal const int Rows = 4;
        [SerializeField] private KeywordListUI panel;
        [SerializeField] private Vector3[] positions;
        [SerializeField] private Vector3[] scales;
        [SerializeField] private int count;
        private Canvas canvas;

        internal static void Prepare(KeywordListUI panel, int count)
        {
            var layout = panel.GetComponent<KeywordColumns>();
            if (!layout && count <= Rows && count <= panel.keywordList.Length) return;
            if (!layout)
            {
                layout = panel.gameObject.AddComponent<KeywordColumns>();
                layout.Initialize(panel);
            }
            layout.count = count;
            layout.Expand();
            layout.enabled = count > Rows;
            layout.Arrange();
        }

        private void Initialize(KeywordListUI owner)
        {
            panel = owner;
            positions = new Vector3[Rows];
            scales = new Vector3[Rows];
            for (int row = 0; row < Rows; row++)
            {
                var slot = owner.keywordList[Math.Min(row, owner.keywordList.Length - 1)].transform;
                positions[row] = slot.localPosition;
                scales[row] = slot.localScale;
                if (row >= owner.keywordList.Length)
                    positions[row].y = positions[row - 1].y - ((RectTransform)slot).rect.height * slot.localScale.y;
            }
        }

        private void Expand()
        {
            int capacity = panel.keywordList.Length;
            if (capacity >= count) return;
            var slots = panel.keywordList;
            Array.Resize(ref slots, count);
            for (int i = capacity; i < count; i++)
            {
                var source = slots[Math.Min(i % Rows, capacity - 1)];
                var slot = Instantiate(source, source.transform.parent, false);
                // A tooltip extending across another page must not capture the pointer.
                foreach (var graphic in slot.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
                slots[i] = slot;
            }
            panel.keywordList = slots;
        }

        // Library details can initialize at zero scale, and hand cards animate
        // after Init. Recheck the screen edges only while overflow is visible.
        private void LateUpdate() => Arrange();

        private void Arrange()
        {
            if (count <= Rows)
            {
                for (int i = 0; i < Math.Min(Rows, panel.keywordList.Length); i++)
                {
                    var slot = panel.keywordList[i].transform;
                    slot.localPosition = positions[i];
                    slot.localScale = scales[i];
                }
                return;
            }

            var first = (RectTransform)panel.keywordList[0].transform;
            float width = first.rect.width * scales[0].x;
            float left = positions[0].x + first.rect.xMin * scales[0].x;
            bool onLeft = transform.localPosition.x < 0;
            float anchor = onLeft ? left + width : left;
            float scale = 1f;
            int columns = (count + Rows - 1) / Rows;
            if (!canvas) canvas = GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas && transform.localScale.x > 0 && width > 0)
            {
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                float ScreenX(float x) => RectTransformUtility.WorldToScreenPoint(camera,
                    transform.TransformPoint(new Vector3(x, 0, 0))).x;
                float start = ScreenX(anchor);
                float pixels = ScreenX(anchor + width) - start;
                float space = onLeft ? start : Screen.width - start;
                if (pixels > 0 && space < columns * pixels)
                {
                    // Mirror the inner edge across the card if its other side has more room.
                    float cardCenter = -transform.localPosition.x / transform.localScale.x;
                    float other = 2f * cardCenter - anchor;
                    float opposite = onLeft ? Screen.width - ScreenX(other) : ScreenX(other);
                    if (opposite > space)
                    {
                        onLeft = !onLeft;
                        anchor = other;
                        space = opposite;
                    }
                    if (space > 0) scale = Mathf.Min(1f, space / (columns * pixels));
                }
            }
            for (int i = 0; i < count; i++)
            {
                int row = i % Rows;
                int column = i / Rows;
                var position = positions[row];
                position.x = anchor + (position.x - left + (onLeft ? -column - 1 : column) * width) * scale;
                position.y *= scale;
                var slot = panel.keywordList[i].transform;
                slot.localPosition = position;
                slot.localScale = scales[row] * scale;
            }
        }
    }
}
