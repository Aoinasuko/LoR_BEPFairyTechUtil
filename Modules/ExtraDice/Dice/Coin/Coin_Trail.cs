using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    // The stock emotion particle follows a curve into a character profile and
    // invokes OnAcquireCoin there. Draw the wake in the score gauge's own canvas
    // so it follows the coin without running that separate gameplay effect.
    internal sealed class Coin_Trail : MaskableGraphic
    {
        private const int Segments = 20;
        private static readonly float[] Across = { -1f, -.52f, -.16f, 0f, .16f, .52f, 1f };
        private static readonly Color32 Edge = new Color32(255, 150, 18, 0);
        private static readonly Color32 Halo = new Color32(255, 174, 26, 82);
        private static readonly Color32 Gold = new Color32(255, 213, 74, 237);
        private static readonly Color32 Core = new Color32(255, 249, 184, 255);
        private static readonly Color32[] Colors = { Edge, Halo, Gold, Core, Gold, Halo, Edge };
        private Vector2 start, bend, end;
        private float back, front, opacity, radius;

        internal Vector2 Trace(Vector2 from, Vector2 control, Vector2 to, float tail, float head, float fade, float unit)
        {
            start = from;
            bend = control;
            end = to;
            back = tail;
            front = head;
            opacity = fade;
            radius = unit * 8.5f * (.45f + .55f * fade);
            SetVerticesDirty();
            return Point(front);
        }

        private Vector2 Point(float t) => Vector2.Lerp(Vector2.Lerp(start, bend, t), Vector2.Lerp(bend, end, t), t);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (front <= back || opacity <= 0f) return;
            for (int i = 0; i <= Segments; i++)
            {
                float along = (float)i / Segments;
                float t = Mathf.Lerp(back, front, along);
                Vector2 center = Point(t);
                Vector2 tangent = Vector2.Lerp(bend - start, end - bend, t).normalized;
                Vector2 normal = new Vector2(-tangent.y, tangent.x) * (radius * Mathf.Sqrt(along));
                for (int j = 0; j < Across.Length; j++)
                {
                    Color32 ink = Colors[j];
                    ink.a = (byte)(ink.a * opacity * along);
                    int index = mesh.currentVertCount;
                    mesh.AddVert(center + normal * Across[j], ink, Vector2.zero);
                    if (i == 0 || j == 0) continue;
                    int previous = index - Across.Length;
                    mesh.AddTriangle(previous - 1, previous, index);
                    mesh.AddTriangle(previous - 1, index, index - 1);
                }
            }
        }
    }
}
