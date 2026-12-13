using System;
using System.IO;

namespace BEPFTU.DevAnimationEditer
{
    // Relative Resources keys for vanilla battle, motion, status and creature
    // effects. Loading every clip to list names would decompress over 1 GB.
    internal static class SoundCatalog
    {
        internal static readonly string[] Names = ReadNames();

        private static string[] ReadNames()
        {
            using (var stream = typeof(SoundCatalog).Assembly.GetManifestResourceStream("SoundCatalog.txt"))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        }
    }
}
