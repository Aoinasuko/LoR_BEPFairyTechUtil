using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class Guaranteed_Sparkles : MaskableGraphic
    {
        private const string ChildName = "BEP Guaranteed Die Sparkles";
        private static readonly Vector2[] StarOutline =
        {
            new Vector2(0, 1), new Vector2(.13f, .15f), new Vector2(.76f, 0), new Vector2(.13f, -.15f),
            new Vector2(0, -1), new Vector2(-.13f, -.15f), new Vector2(-.76f, 0), new Vector2(-.13f, .15f)
        };
        private Image face;

        internal static void Bind(Image image, bool visible)
        {
            if (image == null) return;
            // A pooled view or an instantiated copy can already have the overlay.
            var existing = image.transform.Find(ChildName);
            if (existing != null)
            {
                if (existing.gameObject.activeSelf != visible) existing.gameObject.SetActive(visible);
                return;
            }
            if (!visible) return;
            var overlay = new GameObject(ChildName, typeof(RectTransform), typeof(CanvasRenderer));
            var bounds = (RectTransform)overlay.transform;
            bounds.SetParent(image.rectTransform, false);
            bounds.anchorMin = Vector2.zero;
            bounds.anchorMax = Vector2.one;
            bounds.offsetMin = bounds.offsetMax = Vector2.zero;
            overlay.AddComponent<Guaranteed_Sparkles>();
        }

        protected override void OnEnable()
        {
            face = GetComponentInParent<Image>();
            raycastTarget = false;
            base.OnEnable();
        }

        private void Update() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (face == null || !face.enabled) return;
            var rect = rectTransform.rect;
            float size = Mathf.Min(rect.width, rect.height);
            if (size <= 0f) return;
            float alpha = face.color.a * face.canvasRenderer.GetAlpha();
            float phase = Time.unscaledTime * .94f + (GetInstanceID() % 37) / 37f;
            // Keep the center free for the attack/defense glyph or the rolled value.
            Twinkle(mesh, rect.center + size * new Vector2(.33f, .29f), size * .23f, phase, alpha);
            Twinkle(mesh, rect.center + size * new Vector2(-.36f, .08f), size * .17f, phase + .36f, alpha);
            Twinkle(mesh, rect.center + size * new Vector2(.17f, -.36f), size * .15f, phase + .68f, alpha);
        }

        private static void Twinkle(VertexHelper mesh, Vector2 center, float radius, float phase, float alpha)
        {
            float pulse = .5f + .5f * Mathf.Cos(phase * 2f * Mathf.PI);
            float opacity = alpha * pulse * pulse;
            if (opacity < .025f) return;
            radius *= .45f + .55f * pulse;
            center.y += (1f - pulse) * radius * .43f;
            AddStar(mesh, center, radius * 1.48f, new Color32(255, 177, 44, (byte)(160 * opacity)), new Color32(255, 184, 42, 0));
            AddStar(mesh, center, radius, new Color32(255, 255, 235, (byte)(255 * opacity)), new Color32(255, 220, 100, (byte)(230 * opacity)));
        }

        private static void AddStar(VertexHelper mesh, Vector2 center, float radius, Color32 core, Color32 tip)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center, core, Vector2.zero);
            foreach (var vertex in StarOutline) mesh.AddVert(center + vertex * radius, tip, Vector2.zero);
            for (int i = 0; i < StarOutline.Length; i++)
                mesh.AddTriangle(start, start + i + 1, start + (i + 1) % StarOutline.Length + 1);
        }
    }
}
