using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    // A soft white flash expands from the original die, revealing the newly bound face underneath.
    internal sealed class DieChange_Flash : MaskableGraphic
    {
        private const string ChildName = "BEP Die Change";
        private const float Duration = .58f;
        private float start;

        internal static void Bind(Image face, float started)
        {
            if (face == null) return;
            var child = face.transform.Find(ChildName);
            if (Time.unscaledTime - started >= Duration)
            {
                if (child != null) child.gameObject.SetActive(false);
                return;
            }
            if (child == null)
            {
                var go = new GameObject(ChildName, typeof(RectTransform), typeof(CanvasRenderer));
                var rect = (RectTransform)go.transform;
                rect.SetParent(face.rectTransform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                go.AddComponent<DieChange_Flash>().raycastTarget = false;
                child = rect;
            }
            var flash = child.GetComponent<DieChange_Flash>();
            flash.start = started;
            child.gameObject.SetActive(true);
            child.SetAsLastSibling();
            flash.SetVerticesDirty();
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime - start >= Duration) gameObject.SetActive(false);
            else SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            float size = Mathf.Min(rect.width, rect.height);
            float t = Mathf.Clamp01((Time.unscaledTime - start) / Duration);
            float outward = 1f - (1f - t) * (1f - t);
            float intensity = 1f - Mathf.SmoothStep(0f, 1f, (t - .10f) / .83f);
            // Concentric strips keep the leading rim bright as the center clears.
            const int segments = 32;
            float rim = size * (.25f + .51f * outward);
            for (int i = 0; i <= segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float ray = i % 8 == 0 ? .56f : i % 4 == 0 ? .29f : .04f;
                Add(mesh, rect.center, intensity);
                Add(mesh, rect.center + axis * (rim * .70f), intensity * (1f - outward));
                Add(mesh, rect.center + axis * rim, intensity * .82f);
                Add(mesh, rect.center + axis * (rim + size * (.19f + ray)), 0f);
                if (i == 0) continue;
                for (int j = i * 4; j < i * 4 + 3; j++)
                {
                    mesh.AddTriangle(j - 4, j, j + 1);
                    mesh.AddTriangle(j - 4, j + 1, j - 3);
                }
            }
        }

        private static void Add(VertexHelper mesh, Vector2 point, float alpha) =>
            mesh.AddVert(point, new Color(1f, 1f, 1f, alpha), Vector2.zero);
    }
}
