using System;
using System.IO;
using UnityEngine;

namespace BEPFTU.DevAnimationEditer
{
    internal sealed class AnimationImage
    {
        internal const int MaxBytes = 8 * 1024 * 1024;
        public string Name;
        public byte[] Bytes;
        private Sprite sprite;
        private Texture2D mask;

        internal Texture2D Mask
        {
            get
            {
                if (sprite != null && sprite.texture.isReadable)
                {
                    mask = ImageDissolve.CreateMask(sprite.texture);
                    sprite.texture.Apply(false, true);
                }
                return mask;
            }
        }
        private bool attempted;

        // Check dimensions before asking the Unity decoder to allocate a texture.
        internal static long Pixels(byte[] data)
        {
            if (data == null || data.Length < 24 || data.Length > MaxBytes)
                throw new InvalidDataException("Expected a PNG or JPEG of up to 8 MiB.");
            if (data[0] == 137 && data[1] == 80 && data[2] == 78 && data[3] == 71 &&
                data[4] == 13 && data[5] == 10 && data[6] == 26 && data[7] == 10 &&
                data[12] == 'I' && data[13] == 'H' && data[14] == 'D' && data[15] == 'R' &&
                Word(data, 16) == 0 && Word(data, 20) == 0)
                return Check(Word(data, 18), Word(data, 22));
            if (data[0] == 255 && data[1] == 216)
            {
                int i = 2;
                while (i + 9 < data.Length && data[i++] == 255)
                {
                    while (i < data.Length && data[i] == 255) i++;
                    if (i + 8 >= data.Length) break;
                    int marker = data[i++];
                    int length = Word(data, i);
                    if (length < 2 || i + length > data.Length || marker == 0xda) break;
                    if (marker >= 0xc0 && marker <= 0xc2 && length >= 8)
                        return Check(Word(data, i + 5), Word(data, i + 3));
                    i += length;
                }
            }
            throw new InvalidDataException("Invalid PNG or JPEG header.");
        }

        private static int Word(byte[] b, int i) => (b[i] << 8) | b[i + 1];

        private static long Check(int w, int h)
        {
            if (w == 0 || h == 0 || w > 4096 || h > 4096)
                throw new InvalidDataException("Image dimensions must be within 4096 × 4096.");
            return (long)w * h;
        }

        internal Sprite Decode()
        {
            if (attempted) return sprite;
            attempted = true;
            Pixels(Bytes);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                // The user can switch to an alpha-sampled edge after the image is loaded.
                if (!ImageConversion.LoadImage(texture, Bytes, false)) throw new InvalidDataException("Invalid image: " + Name);
                texture.wrapMode = TextureWrapMode.Clamp;
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
                return sprite;
            }
            finally { if (!sprite) UnityEngine.Object.Destroy(texture); }
        }

        internal void Release()
        {
            if (sprite)
            {
                UnityEngine.Object.Destroy(sprite.texture);
                UnityEngine.Object.Destroy(sprite);
            }
            if (mask != null) UnityEngine.Object.Destroy(mask);
            mask = null;
            sprite = null;
            attempted = false;
        }
    }
}
