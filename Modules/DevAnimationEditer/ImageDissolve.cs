using System;
using System.Collections.Generic;
using UnityEngine;

namespace BEPFTU.DevAnimationEditer
{
    // Compiled here and embedded verbatim in the exported BehaviourAction.
    // Keep the source sprite at full resolution. Cache one white silhouette
    // per image and sample it for the glowing edge and particle birth points.
    internal sealed class ImageDissolve : IDisposable
    {
        internal readonly SpriteRenderer Image;
        private Surface surface;

        internal ImageDissolve(GameObject host)
        {
            Image = host.AddComponent<SpriteRenderer>();
        }

        internal static Texture2D CreateMask(Texture2D source)
        {
            // JPEGs have no alpha channel. The white texture acts as full coverage.
            if (source.format == TextureFormat.RGB24) return null;
            // The game's sprite shader samples Alpha8 as black. Preserve the
            // unmodified alpha alongside white RGB so the edge tint is exact.
            var mask = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true)
            {
                name = "Image alpha", wrapMode = TextureWrapMode.Clamp
            };
            try
            {
                var white = mask.GetRawTextureData<Color32>();
                if (source.format == TextureFormat.RGBA32 || source.format == TextureFormat.BGRA32 ||
                    source.format == TextureFormat.ARGB32)
                {
                    var pixels = source.GetRawTextureData<byte>();
                    int offset = source.format == TextureFormat.ARGB32 ? 0 : 3;
                    for (int i = 0; i < white.Length; i++)
                        white[i] = new Color32(255, 255, 255, pixels[4 * i + offset]);
                }
                else
                {
                    var pixels = source.GetPixels32();
                    for (int i = 0; i < white.Length; i++)
                        white[i] = new Color32(255, 255, 255, pixels[i].a);
                }
                mask.Apply(false, false);
                return mask;
            }
            catch
            {
                UnityEngine.Object.Destroy(mask);
                throw;
            }
        }

        internal void Hide()
        {
            Image.enabled = false;
            Image.sprite = null;
            if (surface != null) surface.Hide();
        }

        internal void Draw(Texture2D mask, FadeMode mode, float elapsed, float duration, float direction,
            Color edge, float size, float speed)
        {
            if (duration > 0 && elapsed >= duration)
            {
                Hide();
                return;
            }
            bool wipe = mode != FadeMode.Uniform && duration > 0f && elapsed > 0f;
            Image.enabled = !wipe;
            if (!wipe)
            {
                if (surface != null) surface.Hide();
                return;
            }
            if (surface == null) surface = new Surface(Image);
            var sweep = new Sweep(Image.sprite.bounds.size, direction, elapsed / duration);
            edge.a = Image.color.a;
            surface.Render(Image, mask, sweep, edge, mode == FadeMode.Particles, duration, size, speed);
        }

        public void Dispose()
        {
            surface?.Dispose();
            if (Image != null) UnityEngine.Object.Destroy(Image.gameObject);
        }

        // Clip and emit in the original image's coordinates. Mirror the finished
        // mesh with the sprite and inherit its rotation from the parent.
        internal struct Sweep
        {
            internal readonly Vector2 Direction, Half;
            internal readonly float Radius, Cut, Progress;
            internal Sweep(Vector2 bounds, float angle, float progress)
            {
                double rad = angle * (Math.PI / 180.0);
                Direction = new Vector2((float)Math.Sin(rad), -(float)Math.Cos(rad));
                Half = bounds * .5f;
                Radius = Math.Abs(Direction.x) * Half.x + Math.Abs(Direction.y) * Half.y;
                Progress = progress;
                Cut = (progress * 2f - 1f) * Radius;
            }

            internal float Depth(Vector2 p) => p.x * Direction.x + p.y * Direction.y - Cut;

            // Clip the four corners against the moving line. The remaining
            // polygon is convex and has at most five vertices.
            internal int Clip(Vector2[] result, float min = 0)
            {
                int count = 0;
                var previous = new Vector2(Half.x, -Half.y);
                float from = Depth(previous) - min;
                for (int i = 0; i < 4; ++i)
                {
                    var next = new Vector2(i < 2 ? -Half.x : Half.x, i == 0 || i == 3 ? -Half.y : Half.y);
                    float to = Depth(next) - min;
                    if ((from < 0f) != (to < 0f))
                        result[count++] = previous + (next - previous) * (from / (from - to));
                    if (to >= 0f) result[count++] = next;
                    previous = next;
                    from = to;
                }
                return count;
            }

            internal int Band(float min, float max, Vector2[] scratch, Vector2[] result)
            {
                int n = Clip(scratch, min);
                if (n == 0) return 0;
                int count = 0;
                var previous = scratch[n - 1];
                float from = max - Depth(previous);
                for (int i = 0; i < n; ++i)
                {
                    var next = scratch[i];
                    float to = max - Depth(next);
                    if ((from < 0f) != (to < 0f))
                        result[count++] = previous + (next - previous) * (from / (from - to));
                    if (to >= 0f) result[count++] = next;
                    previous = next;
                    from = to;
                }
                return count;
            }
        }

        private sealed class Surface : IDisposable
        {
            private readonly Mesh mesh = new Mesh { name = "Dice image dissolve" };
            private readonly MeshRenderer renderer;
            private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<Color32> colors = new List<Color32>();
            private readonly List<int> body = new List<int>(), light = new List<int>();
            private readonly List<int> sparks = new List<int>();
            private readonly Vector2[] polygon = new Vector2[8], scratch = new Vector2[8];
            private Texture2D texture, coverage;
            private Vector2 uvScale;
            private bool flipX;

            internal Surface(SpriteRenderer source)
            {
                var child = new GameObject("Image edge") { layer = source.gameObject.layer };
                child.transform.SetParent(source.transform, false);
                mesh.MarkDynamic();
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = child.AddComponent<MeshRenderer>();
                // Body uses the original image, edge uses its exact alpha, and
                // detached particles are free to fly beyond the silhouette.
                renderer.sharedMaterials = new[] { source.sharedMaterial, source.sharedMaterial, source.sharedMaterial };
                properties.SetTexture("_MainTex", Texture2D.whiteTexture);
                renderer.SetPropertyBlock(properties, 2);
            }

            internal void Hide() => renderer.enabled = false;
            public void Dispose() => UnityEngine.Object.Destroy(mesh);

            internal void Render(SpriteRenderer source, Texture2D mask, Sweep sweep, Color edge, bool particles,
                float duration, float size, float speed)
            {
                if (texture != source.sprite.texture)
                {
                    texture = source.sprite.texture;
                    properties.SetTexture("_MainTex", texture);
                    renderer.SetPropertyBlock(properties, 0);
                    coverage = mask;
                    properties.SetTexture("_MainTex", mask != null ? mask : Texture2D.whiteTexture);
                    renderer.SetPropertyBlock(properties, 1);
                }
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = source.sortingOrder;
                flipX = source.flipX;
                uvScale = new Vector2(.5f / sweep.Half.x, .5f / sweep.Half.y);
                vertices.Clear();
                uv.Clear();
                colors.Clear();
                body.Clear();
                light.Clear();
                sparks.Clear();

                int count = sweep.Clip(polygon);
                for (int i = 0; i < count; ++i)
                {
                    Vertex(polygon[i], source.color, UV(polygon[i]));
                    if (i < 2) continue;
                    body.Add(0); body.Add(i - 1); body.Add(i);
                }

                float length = 2 * Math.Max(sweep.Half.x, sweep.Half.y);
                Border(sweep, edge, length, particles);
                if (particles) Sparks(sweep, edge, duration, size * length, speed * length);

                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = 3;
                mesh.SetTriangles(body, 0, false);
                mesh.SetTriangles(light, 1, false);
                mesh.SetTriangles(sparks, 2, false);
                mesh.RecalculateBounds();
                renderer.enabled = true;
            }

            private Vector2 UV(Vector2 p) => new Vector2(.5f + p.x * uvScale.x, .5f + p.y * uvScale.y);

            private float Alpha(Vector2 p)
            {
                var coord = UV(p);
                if (coord.x < 0 || coord.x > 1 || coord.y < 0 || coord.y > 1) return 0;
                if (coverage == null) return 1f;
                // No bilinear leakage from a neighbouring opaque pixel.
                return coverage.GetPixel((int)(coord.x * coverage.width), (int)(coord.y * coverage.height)).a;
            }

            private void Vertex(Vector2 p, Color color, Vector2 coord = default(Vector2))
            {
                vertices.Add(new Vector3(flipX ? -p.x : p.x, p.y, 0));
                colors.Add(color);
                uv.Add(coord);
            }

            // Cut three narrow strips from the same quad. The mask texture
            // multiplies the halo at every pixel, including holes and margins.
            private void Border(Sweep sweep, Color edge, float length, bool particles)
            {
                float glow = Math.Min(length * .045f, sweep.Radius * .15f);
                float strength = edge.a * (particles ? .65f : 1f);
                Strip(sweep, edge, -glow, 0f, 0f, strength);
                Strip(sweep, edge, 0f, glow * .12f, strength, strength);
                Strip(sweep, edge, glow * .12f, glow, strength, 0f);
            }

            private void Strip(Sweep sweep, Color color, float start, float end, float from, float to)
            {
                int offset = vertices.Count;
                int count = sweep.Band(start, end, scratch, polygon);
                for (int i = 0; i < count; ++i)
                {
                    color.a = Mathf.Lerp(from, to, (sweep.Depth(polygon[i]) - start) / (end - start));
                    Vertex(polygon[i], color, UV(polygon[i]));
                    if (i < 2) continue;
                    light.Add(offset); light.Add(offset + i - 1); light.Add(offset + i);
                }
            }

            // Reconstruct the same particle field for any requested frame.
            // No simulation state, game RNG, or extra objects per particle.
            private static float Random01(ref uint state)
            {
                state = unchecked(state * 1664525u + 1013904223u);
                return (state >> 8) * (1f / 16777216f);
            }

            private void Sparks(Sweep sweep, Color edge, float duration, float size, float speed)
            {
                uint seed = 291398u;
                float life = Math.Min(.42f, duration * .48f);
                float end = Math.Min(1f, (1f - sweep.Progress) * 9f);
                float aspect = Math.Min(sweep.Half.x, sweep.Half.y) / Math.Max(sweep.Half.x, sweep.Half.y);
                int count = (int)(440 + 1100 * aspect);
                for (int i = 0; i < count; i++)
                {
                    var p = new Vector2((Random01(ref seed) * 2 - 1) * sweep.Half.x,
                        (Random01(ref seed) * 2 - 1) * sweep.Half.y);
                    float variation = Random01(ref seed);
                    float age = -sweep.Depth(p) * duration / (2f * sweep.Radius);
                    if (age < 0 || age >= life) continue;
                    float alpha = Alpha(p);
                    if (alpha <= .01f) continue;
                    float remaining = 1 - age / life;
                    float radius = size * (.26f + .44f * variation) * (.55f + .45f * remaining);
                    var point = p - sweep.Direction * (speed * age * (.7f + variation * .6f));
                    var color = edge;
                    color.a *= end * remaining * (float)Math.Sqrt(alpha);
                    Diamond(point, radius * 1.9f, color, .28f);
                    Diamond(point, radius, color, 1f);
                }
            }

            private void Diamond(Vector2 p, float r, Color color, float strength)
            {
                int center = vertices.Count;
                color.a *= strength;
                Vertex(p, color);
                color.a = 0;
                Vertex(new Vector2(p.x, p.y + r), color);
                Vertex(new Vector2(p.x + r, p.y), color);
                Vertex(new Vector2(p.x, p.y - r), color);
                Vertex(new Vector2(p.x - r, p.y), color);
                for (int j = 0; j < 4; j++)
                {
                    sparks.Add(center);
                    sparks.Add(center + 1 + j);
                    sparks.Add(center + 1 + (j + 1) % 4);
                }
            }
        }
    }
}
