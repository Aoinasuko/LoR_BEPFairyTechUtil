using System.Collections.Generic;
using LOR_DiceSystem;
using UI;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class Coin_Faces
    {
        private sealed class Glyph
        {
            internal Color32[] Pixels;
            internal int Left, Bottom, Width, Height;

            internal float Alpha(float x, float y)
            {
                int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
                int offset = iy * SampleSize + ix;
                float lower = Mathf.Lerp(Pixels[offset].a, Pixels[offset + 1].a, x - ix);
                float upper = Mathf.Lerp(Pixels[offset + SampleSize].a, Pixels[offset + SampleSize + 1].a, x - ix);
                return Mathf.Lerp(lower, upper, y - iy) / 255f;
            }
        }

        private const int SampleSize = 192;
        private static readonly Dictionary<BehaviourDetail, Glyph> Glyphs = new Dictionary<BehaviourDetail, Glyph>();
        private static readonly Dictionary<(BehaviourDetail, DieStyle, bool, bool, bool), Sprite> Faces =
            new Dictionary<(BehaviourDetail, DieStyle, bool, bool, bool), Sprite>();
        private static Sprite clear;

        internal static Sprite Side(BehaviourDetail detail, DieStyle style, bool heads, bool active, bool page = false)
        {
            var key = (detail, style, heads, active, page);
            if (!Faces.TryGetValue(key, out var sprite) || sprite == null)
                Faces[key] = sprite = Mint(style, heads, active, page, GlyphFor(detail));
            return sprite;
        }

        internal static Sprite Clear
        {
            get
            {
                if (clear != null) return clear;
                var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                texture.SetPixel(0, 0, Color.clear);
                texture.Apply(false, true);
                return clear = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f));
            }
        }

        private static Glyph GlyphFor(BehaviourDetail detail)
        {
            if (Glyphs.TryGetValue(detail, out var glyph)) return glyph;
            var originals = UISpriteDataManager.instance._cardBehaviourDetailIcons;
            int index = (int)detail;
            if (index < 0 || index >= originals.Count || originals[index] == null) return null;
            var sprite = originals[index];
            var sheet = sprite.texture;
            var rect = sprite.rect;
            var prior = RenderTexture.active;
            var target = RenderTexture.GetTemporary(SampleSize, SampleSize, 0, RenderTextureFormat.ARGB32);
            var copy = new Texture2D(SampleSize, SampleSize, TextureFormat.RGBA32, false);
            try
            {
                // Stock icon sheets are GPU-only. Isolate the white native glyph from its colored hexagon.
                Graphics.Blit(sheet, target, new Vector2(rect.width / sheet.width, rect.height / sheet.height),
                    new Vector2(rect.x / sheet.width, rect.y / sheet.height));
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, SampleSize, SampleSize), 0, 0, false);
                var pixels = copy.GetPixels32();
                int left = SampleSize, bottom = SampleSize, right = -1, top = -1;
                for (int y = 0; y < SampleSize; y++)
                    for (int x = 0; x < SampleSize; x++)
                    {
                        int i = y * SampleSize + x;
                        var p = pixels[i];
                        int white = System.Math.Min(p.r, System.Math.Min(p.g, p.b));
                        int chroma = System.Math.Max(p.r, System.Math.Max(p.g, p.b)) - white;
                        float dx = (x + .5f) / SampleSize - .5f, dy = (y + .5f) / SampleSize - .5f;
                        p.a = dx * dx + dy * dy < .15f
                            ? (byte)(p.a * Mathf.Clamp01((white - 170f) / 64f) * Mathf.Clamp01((65f - chroma) / 25f)) : (byte)0;
                        pixels[i] = p;
                        if (p.a < 210) continue;
                        left = System.Math.Min(left, x); right = System.Math.Max(right, x);
                        bottom = System.Math.Min(bottom, y); top = System.Math.Max(top, y);
                    }
                glyph = right < left ? null : new Glyph { Pixels = pixels, Left = left, Bottom = bottom,
                    Width = right - left + 1, Height = top - bottom + 1 };
                Glyphs[detail] = glyph;
                return glyph;
            }
            finally
            {
                RenderTexture.active = prior;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(copy);
            }
        }

        private static Sprite Mint(DieStyle style, bool heads, bool active, bool page, Glyph glyph)
        {
            const int size = 128;
            // Padding scales just the visible page icon, leaving its slot, text, and spacing intact.
            int pad = page ? 14 : 0;
            int canvas = size + 2 * pad;
            var texture = new Texture2D(canvas, canvas, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[canvas * canvas];
            Color rimDark = style.CoinDark;
            Color rim = style.Glow;
            Color surface = heads ? style.Face : style.CoinTails;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f - size * .5f) / 62f, dy = (y + .5f - size * .5f) / 62f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f) continue;
                    float light = Mathf.Clamp01(.6f + (dy - dx) * .2f);
                    Color color = surface * (.83f + .17f * light);
                    if (r > .77f) color = r > .965f || r < .80f ? rimDark : Color.Lerp(rimDark, rim, .68f + .32f * light);
                    if (r > .89f && r < .92f) color = Color.Lerp(rim, Color.white, .38f * light);
                    color.a = Mathf.Clamp01((1f - r) * 62f);
                    pixels[(y + pad) * canvas + x + pad] = color;
                }

            if (glyph != null)
            {
                float scale = (active ? 66f : 72f) / Mathf.Max(glyph.Width, glyph.Height);
                int width = Mathf.RoundToInt(glyph.Width * scale), height = Mathf.RoundToInt(glyph.Height * scale);
                int x0 = (canvas - width) / 2, y0 = (canvas - height) / 2;
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        float gx = glyph.Left + (x + .5f) * glyph.Width / width - .5f;
                        float gy = glyph.Bottom + (y + .5f) * glyph.Height / height - .5f;
                        int i = (y0 + y) * canvas + x0 + x;
                        pixels[i] = Color.Lerp(pixels[i], style.IconColor, glyph.Alpha(gx, gy));
                    }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, canvas, canvas), new Vector2(.5f, .5f),
                100f, 0, SpriteMeshType.FullRect);
        }
    }
}
