using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BEPRaidBattle
{
    // Content-addressed copies keep each native backup tied to its own clear history.
    internal static class RaidArchive
    {
        private const int MaxBytes = 8 * 1024 * 1024;

        private static string Digest(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        internal static string Read(string folder, string digest)
        {
            if (digest == null || digest.Length != 64 || !digest.All(Uri.IsHexDigit))
                throw new InvalidDataException("Invalid raid revision.");
            string path = Path.Combine(folder, digest);
            try { return Encoding.UTF8.GetString(Verified(path + ".xml", digest)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
            {
                return Encoding.UTF8.GetString(Verified(path + ".bak", digest));
            }
        }

        private static byte[] Verified(string path, string digest)
        {
            if (new FileInfo(path).Length > MaxBytes) throw new InvalidDataException("Oversized raid progress.");
            byte[] bytes = File.ReadAllBytes(path);
            if (Digest(bytes) != digest) throw new InvalidDataException("Damaged raid progress.");
            return bytes;
        }

        internal static string Write(string folder, string xml)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(xml);
            if (bytes.Length > MaxBytes) throw new InvalidDataException("Oversized raid progress.");
            string digest = Digest(bytes);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, digest);
            Publish(path + ".xml", bytes, digest);
            Publish(path + ".bak", bytes, digest);
            return digest;
        }

        private static void Publish(string path, byte[] bytes, string digest)
        {
            if (File.Exists(path) && new FileInfo(path).Length == bytes.Length && Digest(File.ReadAllBytes(path)) == digest)
                return;
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                Verified(temporary, digest);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
