using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Serialization;
using BEPFTU.Base;
using GameSave;
using HarmonyLib;

namespace BEPFTU.PageExplorationBattle
{
    // Exploration inventory and transferred definitions have independent revisions.
    internal static class ExplorationSave
    {
        private const string Key = "bep.fairytechutil.exploration.v1";
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(ExplorationData));
        private static string revision;
        private static int slot = 1;
        [ThreadStatic] private static Action<bool> observeWrite;
        private static string Folder => ModPaths.SaveFolder("PageExplorationBattle");

        internal static byte[] Encode(ExplorationData data)
        {
            data.Validate();
            return Compress(Serializer, data);
        }

        internal static byte[] Compress(XmlSerializer serializer, object value)
        {
            using (var buffer = new MemoryStream())
            {
                using (var stream = new GZipStream(buffer, CompressionMode.Compress, true))
                    serializer.Serialize(stream, value);
                return buffer.ToArray();
            }
        }

        internal static ExplorationData Decode(byte[] bytes)
        {
            var data = (ExplorationData)Decompress(Serializer, bytes);
            data.Validate();
            return data;
        }

        internal static object Decompress(XmlSerializer serializer, byte[] bytes)
        {
            using (var stream = new GZipStream(new MemoryStream(bytes, false), CompressionMode.Decompress))
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings {
                XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 16 * 1024 * 1024 }))
                return serializer.Deserialize(reader);
        }

        private static string Digest(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        internal static ExplorationData Read()
        {
            if (revision == null) return new ExplorationData { Version = 1 };
            if (revision.Length != 64 || !revision.All(Uri.IsHexDigit))
                throw new InvalidDataException("Invalid exploration revision.");
            var path = Path.Combine(Folder, revision + ".xml.gz");
            if (new FileInfo(path).Length > 16 * 1024 * 1024) throw new InvalidDataException("Oversized exploration save.");
            var bytes = File.ReadAllBytes(path);
            if (Digest(bytes) != revision) throw new InvalidDataException("Damaged exploration save.");
            return Decode(bytes);
        }

        // Called with the original library and original singletons installed.
        internal static void Write(ExplorationData data)
        {
            int credit = ExplorationServices.DepositAndSave == null ? 0 : data.PendingPoints;
            string previous = revision;
            data.PendingPoints -= credit;
            try
            {
                byte[] bytes = Encode(data);
                string digest = Digest(bytes);
                if (previous == digest && credit == 0) return;
                string path = Path.Combine(Folder, digest + ".xml.gz");
                if (!File.Exists(path))
                {
                    var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            file.Write(bytes, 0, bytes.Length);
                            file.Flush(true);
                        }
                        File.Move(temp, path);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                }
                if (Digest(File.ReadAllBytes(path)) != digest) throw new IOException("Exploration save verification failed.");
                revision = digest;
                if (credit != 0) ExplorationServices.DepositAndSave(credit);
                else SaveSlot();
            }
            catch
            {
                data.PendingPoints += credit;
                revision = previous;
                throw;
            }
        }

        // SavePlayData returns true when dispatch succeeds, even if the platform
        // subsequently reports a failed write. Shop deposits do their own check.
        private static void SaveSlot()
        {
            var previous = observeWrite;
            bool? written = null;
            observeWrite = success => written = success;
            try
            {
                if (!Singleton<SaveManager>.Instance.SavePlayData(slot) || written == false)
                    throw new IOException("SavePlayData failed.");
            }
            finally { observeWrite = previous; }
        }

        [HarmonyPatch]
        private static class CheckWrite
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(PlatformCore_steam), nameof(PlatformCore_steam.SavePlayData));
                yield return AccessTools.DeclaredMethod(typeof(PlatformCore_default), nameof(PlatformCore_default.SavePlayData));
            }

            private static void Prefix(ref Action<bool> callback)
            {
                var observe = observeWrite;
                if (observe == null) return;
                var original = callback;
                callback = success => { observe(success); original(success); };
            }
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
        private static class Reset
        {
            private static void Prefix()
            {
                revision = null;
                slot = 1;
                CampaignCatalog.Reset();
            }
        }

        [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.LoadPlayDataFromSaveFile))]
        private static class DetectSlot
        {
            private static void Prefix(int slot, ref Action<bool> callback)
            {
                var original = callback;
                callback = success =>
                {
                    if (success) ExplorationSave.slot = slot;
                    original(success);
                };
            }
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.LoadFromSaveData))]
        private static class Load
        {
            // PageAppend reconstructs recipes in its own prefix, before Ruina
            // creates inventory rows. Resolve both ingredients even at zero stock.
            [HarmonyPriority(Priority.First)]
            [HarmonyBefore(ModPaths.PackageId + ".pageappend")]
            private static void Prefix(SaveData data)
            {
                var storage = data.GetData("customStorage");
                var error = CampaignCatalog.Restore(storage);
                if (error != null) UnityEngine.Debug.LogWarning("[BEPFTU] Cannot restore transferred pages. " + error);
                var marker = storage?.GetData(Key);
                revision = marker == null ? null : marker.GetStringSelf() ?? "";
            }
        }

        [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.SavePlayData))]
        private static class Link
        {
            private static void Prefix(int slot, SaveData savedata)
            {
                var storage = savedata.GetData("customStorage");
                if (storage == null)
                {
                    if (revision == null && CampaignCatalog.Empty && !CampaignCatalog.Unavailable) return;
                    storage = new SaveData();
                    savedata.AddData("customStorage", storage);
                }
                storage.GetDictionarySelf().Remove(Key);
                if (revision != null) storage.AddData(Key, new SaveData(revision));
                CampaignCatalog.Save(storage, slot);
            }
        }
    }
}
