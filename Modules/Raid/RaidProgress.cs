using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using BEPFTU.Base;
using GameSave;
using HarmonyLib;
using UnityEngine;

namespace BEPRaidBattle
{
    internal static class RaidProgress
    {
        private const string LegacyKey = Entry.PackageId + ".progress.v1";
        private const string RevisionKey = ModPaths.PackageId + ".raid.revision.v1";
        private static readonly HashSet<LorId> cleared = new HashSet<LorId>();
        private static Guid profile;
        private static SaveData revision, legacy;
        internal static bool Readable { get; private set; } = true;

        internal static bool IsCleared(LorId key) => cleared.Contains(key);

        internal static void Record(LorId key)
        {
            if (!Readable || !cleared.Add(key)) return;
            if (profile == Guid.Empty) profile = Guid.NewGuid();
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

        internal static void Load(SaveData data, string folder = null)
        {
            cleared.Clear();
            profile = Guid.Empty;
            var storage = data?.GetData("customStorage");
            revision = storage?.GetData(RevisionKey);
            legacy = storage?.GetData(LegacyKey);
            if (legacy?.GetDataType() == SaveDataType.String && legacy.GetStringSelf() == "") legacy = null;
            Readable = revision == null && legacy == null;
            if (Readable) return;
            if (revision != null)
            {
                string xml = RaidArchive.Read(folder ?? ModPaths.SaveFolder("Raid"), revision.GetStringSelf());
                using (var input = new StringReader(xml)) Merge(input);
                Readable = true;
                return;
            }

            // Old versions merged the portable XML with the profile file. Do that
            // once, never when loading a specific revision of a newer save.
            string snapshot = legacy.GetStringSelf() ?? throw new InvalidDataException("Invalid embedded raid progress.");
            using (var input = new StringReader(snapshot)) Merge(input);
            Readable = true; // A damaged optional copy cannot invalidate the embedded progress.
            string path = Path.Combine(folder ?? ModPaths.SaveFolder("Raid"), profile.ToString("N") + ".xml");
            if (File.Exists(path))
                using (var file = new StreamReader(path)) Merge(file);
        }

        internal static void Save(SaveData data, string folder = null)
        {
            try
            {
                if (Readable && profile != Guid.Empty)
                {
                    var digest = RaidArchive.Write(folder ?? ModPaths.SaveFolder("Raid"), Encode());
                    revision = new SaveData(digest);
                    legacy = null;
                }
            }
            finally
            {
                // Ruina merges custom storage across loads. Replace only our keys
                // on the outgoing snapshot, retaining the old data on an I/O error.
                var storage = data.GetData("customStorage");
                if (storage == null && (revision != null || legacy != null))
                    data.AddData("customStorage", storage = new SaveData());
                storage?.GetDictionarySelf().Remove(LegacyKey);
                storage?.GetDictionarySelf().Remove(RevisionKey);
                if (revision != null) storage.AddData(RevisionKey, revision);
                if (legacy != null) storage.AddData(LegacyKey, legacy);
            }
        }

        private static void Warn(Exception e) => Debug.LogWarning("[B.E.P Raid Battle] Raid progress: " + e.Message);

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
        private static class NewLibrary
        {
            private static void Postfix() => Load(null);
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.LoadFromSaveData))]
        private static class LoadLibrary
        {
            private static void Postfix(SaveData data)
            {
                try { Load(data); }
                catch (Exception e) { Warn(e); }
            }
        }

        [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.SavePlayData))]
        private static class SaveLibrary
        {
            [HarmonyAfter(ModPaths.PackageId + ".pageappend")]
            private static void Prefix(SaveData savedata)
            {
                if (ExplorationServices.Active) return;
                try { Save(savedata); }
                catch (Exception e) { Warn(e); }
            }
        }
    }
}
