using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class Evolution_EffectLights : MaskableGraphic
    {
        private struct Evolution_Mote
        {
            internal Vector2 Direction;
            internal float Reach, Delay, Life, Width;
        }

        private static readonly System.Random Variation = new System.Random();
        private readonly Evolution_Mote[] motes = new Evolution_Mote[22];
        private Vector2 origin;
        private float elapsed;

        internal void Setup(Vector2 center)
        {
            origin = center;
            raycastTarget = false;
            float phase = (float)Variation.NextDouble() * Mathf.PI;
            for (int i = 0; i < motes.Length; i++)
            {
                float angle = phase + (i + (float)Variation.NextDouble() * 0.65f) * 2f * Mathf.PI / motes.Length;
                motes[i] = new Evolution_Mote {
                    Direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
                    Reach = 0.45f + (float)Variation.NextDouble() * 0.40f,
                    Delay = 0.25f + (float)Variation.NextDouble() * 0.15f,
                    Life = 0.27f + (float)Variation.NextDouble() * 0.15f,
                    Width = 0.006f + (float)Variation.NextDouble() * 0.008f
                };
            }
        }

        internal void At(float time)
        {
            elapsed = time;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            float scale = Mathf.Min(rect.width, rect.height);
            var center = rect.min + Vector2.Scale(origin, rect.size);
            foreach (var mote in motes)
            {
                float t = (elapsed - mote.Delay) / mote.Life;
                if (t <= 0 || t >= 1) continue;
                float outward = t * (2f - t);
                var pos = center + mote.Direction * (scale * (0.07f + outward * mote.Reach));
                float fade = Mathf.Sin(t * Mathf.PI);
                float width = scale * mote.Width * fade;
                var glow = new Color32(255, 222, 141, (byte)(160 * fade));
                var core = new Color32(244, 252, 255, (byte)(250 * fade));
                Diamond(mesh, pos, mote.Direction, width * 1.9f, width * (7f - 3f * t), glow);
                Diamond(mesh, pos, Vector2.up, width * 0.68f, width * 2.5f, core);
            }
            float flash = 1f - Mathf.Clamp01(Mathf.Abs(elapsed - 0.37f) / 0.14f);
            if (flash <= 0) return;
            var ivory = new Color32(255, 250, 214, (byte)(210 * flash));
            Diamond(mesh, center, Vector2.right, scale * 0.017f * flash, scale * 0.27f * flash, ivory);
            Diamond(mesh, center, Vector2.up, scale * 0.013f * flash, scale * 0.15f * flash, ivory);
        }

        private static void Diamond(VertexHelper mesh, Vector2 pos, Vector2 axis, float width, float length, Color32 color)
        {
            var across = new Vector2(-axis.y, axis.x) * width;
            var end = axis * length;
            var edge = new Color32(color.r, color.g, color.b, 0);
            int n = mesh.currentVertCount;
            mesh.AddVert(pos, color, Vector2.zero);
            mesh.AddVert(pos + end, edge, Vector2.zero);
            mesh.AddVert(pos + across, edge, Vector2.zero);
            mesh.AddVert(pos - end, edge, Vector2.zero);
            mesh.AddVert(pos - across, edge, Vector2.zero);
            mesh.AddTriangle(n, n + 2, n + 1);
            mesh.AddTriangle(n, n + 3, n + 2);
            mesh.AddTriangle(n, n + 4, n + 3);
            mesh.AddTriangle(n, n + 1, n + 4);
        }
    }
}
