using System.Collections.Generic;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class Subtractive_IconMask
    {
        private static readonly Dictionary<Sprite, Sprite> Masks = new Dictionary<Sprite, Sprite>();
        private static readonly Dictionary<Sprite, Sprite> HighContrastMasks = new Dictionary<Sprite, Sprite>();

        internal static Sprite For(Sprite source, bool preserveGlyph)
        {
            if (source == null) return null;
            var cache = preserveGlyph ? HighContrastMasks : Masks;
            if (cache.TryGetValue(source, out var mask) && mask != null) return mask;

            // Ruina's detail sprites are slices of non-readable colored UI textures.
            // Keep the shape, shading, and alpha, and supply the die color through the Image.
            var rect = source.rect;
            int width = Mathf.RoundToInt(rect.width), height = Mathf.RoundToInt(rect.height);
            var atlas = source.texture;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            try
            {
                var scale = new Vector2(rect.width / atlas.width, rect.height / atlas.height);
                var offset = new Vector2(rect.x / atlas.width, rect.y / atlas.height);
                Graphics.Blit(atlas, target, scale, offset);
                RenderTexture.active = target;
                var image = new Texture2D(width, height, TextureFormat.RGBA32, false)
                    { wrapMode = TextureWrapMode.Clamp, filterMode = atlas.filterMode };
                var bounds = new Rect(0, 0, width, height);
                image.ReadPixels(bounds, 0, 0, false);
                var pixels = image.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    var p = pixels[i];
                    byte value = System.Math.Max(p.r, System.Math.Max(p.g, p.b));
                    if (preserveGlyph && value != 0)
                    {
                        // Saturated red/blue/gold and the white glyph can share the same peak
                        // channel. Keep the glyph bright and darken the colored field beneath it.
                        int min = System.Math.Min(p.r, System.Math.Min(p.g, p.b));
                        value = (byte)((value + 3 * min * min / value) / 4);
                    }
                    pixels[i] = new Color32(value, value, value, p.a);
                }
                image.SetPixels32(pixels);
                image.Apply(false, true);
                var pivot = new Vector2(source.pivot.x / width, source.pivot.y / height);
                mask = Sprite.Create(image, bounds, pivot, source.pixelsPerUnit, 0, SpriteMeshType.FullRect, source.border);
                cache[source] = mask;
                return mask;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
