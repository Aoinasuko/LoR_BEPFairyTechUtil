using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization.Formatters.Binary;
using System.Security.Cryptography;
using GameSave;

namespace BEPPageAppend
{
    internal static class LegacyMigration
    {
        internal static void Commit(int slot, SaveData legacyRoot, SaveData cleanRoot)
        {
            CommitAt(SaveManager.savePath, slot, legacyRoot, cleanRoot);
        }

        private static void CommitAt(string directory, int slot, SaveData legacyRoot, SaveData cleanRoot)
        {
            var oldStorage = legacyRoot?.GetData("customStorage");
            var newStorage = cleanRoot?.GetData("customStorage");
            var revision = newStorage?.GetData(CompositionPersistence.RevisionKey);
            if (SaveProjection.EmbeddedRecipes(oldStorage) == null ||
                SaveProjection.EmbeddedRecipes(newStorage) != null ||
                revision == null || revision.GetDataType() != SaveDataType.String ||
                string.IsNullOrEmpty(revision.GetStringSelf()) ||
                SaveProjection.HasGeneratedPackage(cleanRoot))
                throw new InvalidDataException(L10n.Get("CoreMigrationInvalid"));

            string main = Path.Combine(directory, SaveManager.GetSaveFilename(slot));
            string temporary = Path.Combine(directory, SaveManager.GetTmpSaveFilename(slot));
            string archive = Path.Combine(BEPFTU.Base.ModPaths.SaveFolder("PageAppend"), "legacy", "slot-" + slot.ToString(CultureInfo.InvariantCulture));
            string oldDigest = Hash(Serialize(legacyRoot));
            byte[] output = Serialize(cleanRoot);
            string newDigest = Hash(output);

            // The Steam writer uses File.Create (exclusive access). Keep the original open
            // for reading throughout, permitting the atomic rename done by File.Replace.
            using (var mainFile = OpenForCheck(main))
            {
                string actual = Hash(mainFile);
                if (actual == newDigest) return;
                if (actual != oldDigest) throw Changed(main);
                using (var tmpFile = File.Exists(temporary) ? OpenForCheck(temporary) : null)
                {
                    string tmpDigest = tmpFile == null ? null : Hash(tmpFile);
                    string stamp = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ", CultureInfo.InvariantCulture) +
                        "-" + Guid.NewGuid().ToString("N");
                    string stagedMain = main + "." + stamp + ".pending";
                    string stagedTmp = temporary + "." + stamp + ".pending";
                    try
                    {
                        Directory.CreateDirectory(archive);
                        Stage(stagedMain, output, newDigest);
                        if (tmpDigest != newDigest) Stage(stagedTmp, output, newDigest);
                        VerifyCurrent(main, oldDigest);
                        if (tmpDigest != newDigest)
                        {
                            if (tmpDigest == null) File.Move(stagedTmp, temporary);
                            else
                            {
                                VerifyCurrent(temporary, tmpDigest);
                                File.Replace(stagedTmp, temporary, BackupName(archive, temporary, stamp));
                            }
                        }
                        // Commit the playable save last. An interruption before this point
                        // leaves the complete legacy main in place and migration can retry.
                        VerifyCurrent(main, oldDigest);
                        File.Replace(stagedMain, main, BackupName(archive, main, stamp));
                    }
                    finally
                    {
                        if (File.Exists(stagedMain)) File.Delete(stagedMain);
                        if (File.Exists(stagedTmp)) File.Delete(stagedTmp);
                    }
                }
            }
        }

        private static FileStream OpenForCheck(string path)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        }

        private static IOException Changed(string path)
        {
            return new IOException(L10n.Format("CoreMigrationMismatch", path));
        }

        private static void VerifyCurrent(string path, string digest)
        {
            using (var stream = OpenForCheck(path))
                if (Hash(stream) != digest) throw Changed(path);
        }

        private static string BackupName(string archive, string path, string stamp)
        {
            return Path.Combine(archive, Path.GetFileNameWithoutExtension(path) + "." + stamp + ".dat");
        }

        private static byte[] Serialize(SaveData root)
        {
            // Match the Steam game's native representation using only its already-loaded
            // SaveData tree. No file is deserialized by the migration.
            using (var stream = new MemoryStream())
            {
                new BinaryFormatter().Serialize(stream, root.GetSerializedData());
                return stream.ToArray();
            }
        }

        private static string Hash(byte[] bytes)
        {
            using (var stream = new MemoryStream(bytes, false)) return Hash(stream);
        }

        private static string Hash(Stream stream)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(stream));
        }

        private static void Stage(string path, byte[] data, string digest)
        {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                stream.Write(data, 0, data.Length);
                stream.Flush(true);
                stream.Position = 0;
                if (Hash(stream) != digest) throw new IOException(L10n.Get("CoreMigrationWriteFailed"));
            }
        }
    }
}
