using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class Incineration_Embers : MaskableGraphic
    {
        private struct Incineration_Spark
        {
            internal Vector2 Source;
            internal int Heat;
            internal float Start, Life, Width, Drift;
        }
        private readonly Incineration_Spark[] sparks = new Incineration_Spark[20];
        private float time;

        internal void Prepare(int seed, Color32[] paper, ushort[] spread, int width, int height)
        {
            raycastTarget = false;
            var random = new System.Random(seed);
            for (int j = 0; j < sparks.Length; j++)
            {
                for (int tries = 0; tries < 80; tries++)
                {
                    int pixel = random.Next(paper.Length);
                    if (paper[pixel].a < 160 || spread[pixel] > 3300) continue;
                    sparks[j] = new Incineration_Spark {
                        Source = new Vector2((pixel % width + 0.5f) / width, (pixel / width + 0.5f) / height),
                        Heat = spread[pixel], Start = -1, Life = 0.12f + (float)random.NextDouble() * 0.13f,
                        Width = 0.0019f + (float)random.NextDouble() * 0.0027f,
                        Drift = (float)(random.NextDouble() - 0.5) * 0.094f
                    };
                    break;
                }
            }
        }

        internal void Advance(float elapsed, int front)
        {
            time = elapsed;
            for (int i = 0; i < sparks.Length; i++)
                if (sparks[i].Start < 0 && front >= sparks[i].Heat)
                {
                    sparks[i].Start = elapsed;
                    sparks[i].Life = Mathf.Min(sparks[i].Life, Incineration_Effect.Duration - elapsed);
                }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            float size = Mathf.Max(rect.width, rect.height);
            foreach (var spark in sparks)
            {
                if (spark.Start < 0 || spark.Life <= 0) continue;
                float age = (time - spark.Start) / spark.Life;
                if (age < 0 || age >= 1) continue;
                Vector2 p = rect.min + Vector2.Scale(rect.size, spark.Source) +
                    size * new Vector2(spark.Drift * age, 0.080f * age + 0.050f * age * age);
                float width = size * spark.Width * (1f - 0.6f * age);
                var color = new Color32(255, (byte)(194 - 114 * age), (byte)(89 - 68 * age),
                    (byte)(240 * (1f - age)));
                int index = mesh.currentVertCount;
                mesh.AddVert(p + Vector2.left * width, color, Vector2.zero);
                mesh.AddVert(p + Vector2.up * width * 2.7f, color, Vector2.zero);
                mesh.AddVert(p + Vector2.right * width, color, Vector2.zero);
                mesh.AddVert(p + Vector2.down * width * 1.3f, color, Vector2.zero);
                mesh.AddTriangle(index, index + 1, index + 2);
                mesh.AddTriangle(index + 2, index + 3, index);
            }
        }
    }
}
