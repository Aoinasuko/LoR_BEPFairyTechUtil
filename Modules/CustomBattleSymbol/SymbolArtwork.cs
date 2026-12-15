using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using UnityEngine;

namespace BEPFTU.CustomBattleSymbol
{
    internal sealed class SymbolArtwork
    {
        internal struct View
        {
            internal string Path;
            internal float Scale, X, Y;
        }

        internal View Front, Side;
        internal string IconPath;

        internal static SymbolArtwork Read(XmlElement image, string directory)
        {
            if (image == null) return null;
            var root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string FilePath(string attribute, string fallback = null)
            {
                var relative = image.GetAttribute(attribute).Trim();
                if (relative.Length == 0 && fallback != null) return fallback;
                if (Path.IsPathRooted(relative) || relative.Contains(":") ||
                    !string.Equals(Path.GetExtension(relative), ".png", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Image " + attribute + " must be a relative PNG path.");
                var path = Path.GetFullPath(Path.Combine(root, relative));
                if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Image path must be inside the Symbols.xml folder.");
                return path;
            }

            float Number(string key, float fallback)
            {
                if (!image.HasAttribute(key)) return fallback;
                float value = XmlConvert.ToSingle(image.GetAttribute(key));
                if (float.IsInfinity(value) || float.IsNaN(value))
                    throw new InvalidDataException("Invalid Image " + key);
                return value;
            }

            var front = new View
            {
                Path = FilePath("path"), Scale = Number("scale", 1), X = Number("x", 0), Y = Number("y", 0)
            };
            var side = new View
            {
                Path = FilePath("side", front.Path), Scale = Number("sideScale", front.Scale),
                X = Number("sideX", front.X), Y = Number("sideY", front.Y)
            };
            if (front.Scale <= 0 || side.Scale <= 0) throw new InvalidDataException("Image scales must be positive.");
            return new SymbolArtwork { Front = front, Side = side, IconPath = FilePath("icon", front.Path) };
        }

        // Loading is deferred until the first preview or equipment change. Absolute
        // paths keep mods with identically named PNGs independent.
        private static readonly Dictionary<string, Sprite> Images =
            new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        internal static Sprite Load(string path)
        {
            if (Images.TryGetValue(path, out var sprite) && (ReferenceEquals(sprite, null) || sprite)) return sprite;
            Texture2D texture = null;
            try
            {
                var bytes = File.ReadAllBytes(path);
                if (bytes.Length < 24 || bytes[0] != 137 || bytes[1] != 80 || bytes[2] != 78 || bytes[3] != 71 ||
                    bytes[4] != 13 || bytes[5] != 10 || bytes[6] != 26 || bytes[7] != 10)
                    throw new InvalidDataException("Invalid PNG.");
                // A portrait can draw a high-resolution symbol at just a few pixels.
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!ImageConversion.LoadImage(texture, bytes, true)) throw new InvalidDataException("Unreadable PNG.");
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Trilinear;
                // Give every sprite a width of one local unit, regardless of resolution.
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f),
                    texture.width, 0, SpriteMeshType.FullRect);
                sprite.name = Path.GetFileNameWithoutExtension(path);
            }
            catch (Exception error)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                Catalog.Warn(path, error);
                sprite = null;
            }
            Images[path] = sprite;
            return sprite;
        }

        internal static Sprite Icon(GiftModel gift)
        {
            var art = Catalog.Find(gift)?.Artwork;
            if (art == null) return null;
            var front = Load(art.Front.Path);
            return front == null ? null : Load(art.IconPath) ?? front;
        }
    }
}
