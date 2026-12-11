using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using GameSave;
using HarmonyLib;
using UnityEngine;

namespace BEPRaidBattle
{
    internal static class RaidProgress
    {
        private const string StorageKey = Entry.PackageId + ".progress.v1";
        private static readonly HashSet<LorId> cleared = new HashSet<LorId>();
        private static Guid profile;

        internal static bool IsCleared(LorId key) => cleared.Contains(key);

        // The native save carries a portable copy, so Steam Cloud and moving a save
        // between computers also preserve the identity and the contents of the raid file.
        internal static void Record(LorId key)
        {
            if (!cleared.Add(key)) return;
            if (profile == Guid.Empty) profile = Guid.NewGuid();
            var storage = LibraryModel.Instance.CustomStorage;
            storage.SetStageStorgeData(StorageKey, new SaveData(Encode()));
            try
            {
                string path = FilePath();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None,
                    1, FileOptions.DeleteOnClose))
                {
                    string backup = null;
                    try { ReadFile(path); }
                    catch (Exception e) when (e is XmlException || e is InvalidDataException)
                    {
                        Warn(e);
                        backup = path + ".bak";
                    }
                    string xml = Encode();
                    storage.SetStageStorgeData(StorageKey, new SaveData(xml));
                    string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        File.WriteAllText(temporary, xml);
                        if (File.Exists(path)) File.Replace(temporary, path, backup);
                        else File.Move(temporary, path);
                    }
                    finally { if (File.Exists(temporary)) File.Delete(temporary); }
                }
            }
            catch (Exception e) when (IsStorageError(e)) { Warn(e); }
        }

        private static string Encode()
        {
            var document = new XmlDocument { XmlResolver = null };
            var root = document.CreateElement("RaidProgress");
            root.SetAttribute("version", "1");
            root.SetAttribute("profile", profile.ToString("N"));
            document.AppendChild(root);
            foreach (var key in cleared.OrderBy(k => k.packageId, StringComparer.Ordinal).ThenBy(k => k.id))
            {
                var entry = document.CreateElement("Clear");
                entry.SetAttribute("packageId", key.packageId);
                entry.SetAttribute("stageId", key.id.ToString(CultureInfo.InvariantCulture));
                root.AppendChild(entry);
            }
            return document.OuterXml;
        }

        private static string FilePath() => Path.Combine(BEPFTU.Base.ModPaths.SaveFolder("Raid"), profile.ToString("N") + ".xml");

        private static void Merge(TextReader input)
        {
            using (var reader = XmlReader.Create(input, new XmlReaderSettings { XmlResolver = null,
                DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 8 * 1024 * 1024 }))
            {
                var document = new XmlDocument { XmlResolver = null };
                document.Load(reader);
                var root = document.DocumentElement;
                if (root?.Name != "RaidProgress" || root.GetAttribute("version") != "1" ||
                    !Guid.TryParseExact(root.GetAttribute("profile"), "N", out Guid id) || id == Guid.Empty ||
                    (profile != Guid.Empty && id != profile))
                    throw new InvalidDataException("Invalid raid progress header.");
                var entries = new List<LorId>();
                foreach (XmlElement entry in root.SelectNodes("*"))
                {
                    string package = entry.GetAttribute("packageId");
                    if (entry.Name != "Clear" || string.IsNullOrWhiteSpace(package) ||
                        !int.TryParse(entry.GetAttribute("stageId"), NumberStyles.None,
                            CultureInfo.InvariantCulture, out int stageId))
                        throw new InvalidDataException("Invalid cleared raid.");
                    entries.Add(new LorId(package, stageId));
                }
                profile = id;
                cleared.UnionWith(entries);
            }
        }

        private static void ReadFile(string path)
        {
            if (!File.Exists(path)) return;
            using (var file = new StreamReader(path)) Merge(file);
        }

        private static bool IsStorageError(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is XmlException || e is InvalidDataException;
        private static void Warn(Exception e) => Debug.LogWarning("[B.E.P Raid Battle] Raid progress: " + e.Message);

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
        private static class NewLibrary
        {
            private static void Postfix(LibraryModel __instance)
            {
                cleared.Clear();
                profile = Guid.Empty;
                // Native Init resets the library, but reuses its custom-storage dictionary.
                if (__instance.CustomStorage.GetStageStorageData(StorageKey) != null)
                    __instance.CustomStorage.SetStageStorgeData(StorageKey, new SaveData(""));
            }
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.LoadFromSaveData))]
        private static class LoadLibrary
        {
            private static void Postfix(SaveData data)
            {
                cleared.Clear();
                profile = Guid.Empty;
                string snapshot = data.GetData("customStorage")?.GetData(StorageKey)?.GetStringSelf();
                if (string.IsNullOrEmpty(snapshot)) return;
                try
                {
                    using (var input = new StringReader(snapshot)) Merge(input);
                    ReadFile(FilePath());
                    LibraryModel.Instance.CustomStorage.SetStageStorgeData(StorageKey, new SaveData(Encode()));
                }
                catch (Exception e) when (IsStorageError(e)) { Warn(e); }
            }
        }
    }
}
