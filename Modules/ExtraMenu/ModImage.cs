using System;
using System.Collections.Generic;
using System.IO;
using DeviceOfHermes.Resource;
using UnityEngine;

namespace BEPExMenu
{
    internal static class ModImage
    {
        private static readonly Dictionary<string, Sprite> sprites =
            new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        internal static Sprite Load(string root, string relativePath, string source)
        {
            if (string.IsNullOrWhiteSpace(relativePath)) return null;
            string path = null;
            Sprite sprite = null;
            try
            {
                relativePath = relativePath.Trim();
                string fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
                if (Path.IsPathRooted(relativePath) || !fullPath.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase) || !string.Equals(Path.GetExtension(fullPath), ".png", StringComparison.OrdinalIgnoreCase))
                    throw new FormatException("Expected a mod-relative PNG path.");
                path = fullPath;
                if (sprites.TryGetValue(path, out var cached)) return cached;
                sprite = Artwork.CreateSprite(path, 100f);
                if (sprite == null) throw new FormatException("Could not decode PNG.");
                sprite.texture.wrapMode = TextureWrapMode.Clamp;
                sprite.texture.Apply(false, true);
                return sprites[path] = sprite;
            }
            catch (Exception e)
            {
                if (sprite != null)
                {
                    UnityEngine.Object.Destroy(sprite.texture);
                    UnityEngine.Object.Destroy(sprite);
                }
                if (path != null) sprites[path] = null;
                Debug.LogWarning("[B.E.P Ex Menu] " + source + " (image " + relativePath + "): " + e.Message);
                return null;
            }
        }

        internal static void Reset()
        {
            foreach (var sprite in sprites.Values)
                if (sprite != null)
                {
                    UnityEngine.Object.Destroy(sprite.texture);
                    UnityEngine.Object.Destroy(sprite);
                }
            sprites.Clear();
        }
    }
}
