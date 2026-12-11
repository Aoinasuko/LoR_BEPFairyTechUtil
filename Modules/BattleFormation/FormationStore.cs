using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using GameSave;
using HarmonyLib;

namespace BEPSaveBattleFormation
{
    public sealed class FormationPreset
    {
        public string Name;
        public SephirahType Floor;
        public List<MemberPreset> Members = new List<MemberPreset>();
    }

    internal static class FormationStore
    {
        internal const int Capacity = 100;
        private const string LegacyKey = "bep.savebattleformation.slots.v1";
        private const string ProfileKey = "bep.fairytechutil.formations.profile.v1";
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(FormationPreset));
        private static readonly string[] CachedXml = new string[Capacity];
        private static readonly FormationPreset[] CachedPresets = new FormationPreset[Capacity];
        private static string migratedProfile;
        private static int migratedSlot;

        internal static void Reset(CustomSaveStorageModel storage)
        {
            storage.SetStageStorgeData(LegacyKey, new SaveData(SaveDataType.Dictionary));
            storage.SetStageStorgeData(ProfileKey, new SaveData(""));
            migratedProfile = null;
            Array.Clear(CachedXml, 0, Capacity);
            Array.Clear(CachedPresets, 0, Capacity);
        }

        // Vanilla keeps its CustomStorage object when starting a new library. Store a small
        // library identity there, so starting over in the same native slot gets fresh presets.
        // A legacy save without an identity derives one from its embedded presets. A second
        // launch before the game saves that identity then resumes the same migration.
        private static string ProfileFolder(CustomSaveStorageModel storage, bool create)
        {
            var id = storage.GetStageStorageData(ProfileKey)?.GetStringSelf();
            if (!string.IsNullOrEmpty(id) && !Guid.TryParseExact(id, "N", out _))
                throw new InvalidDataException("Invalid battle formation profile");
            if (id != null && id.Length != 0 && id == migratedProfile && GamePersistence.ActiveSlot == migratedSlot) return Folder(id);
            var old = storage.GetStageStorageData(LegacyKey);
            var slots = old?.GetDictionarySelf();
            if (string.IsNullOrEmpty(id))
            {
                if (slots != null && slots.Count != 0) id = LegacyIdentity(slots);
                else if (create) id = Guid.NewGuid().ToString("N");
                else return null;
                storage.SetStageStorgeData(ProfileKey, new SaveData(id));
            }
            var folder = Folder(id);
            if (slots != null)
            {
                for (int index = 0; index < Capacity; ++index)
                {
                    if (!slots.TryGetValue(SlotKey(index), out var data)) continue;
                    var xml = data?.GetStringSelf();
                    var path = SlotFile(folder, index);
                    if (xml != null && !File.Exists(path)) WriteXml(path, xml, overwrite: false);
                }
            }
            migratedProfile = id;
            migratedSlot = GamePersistence.ActiveSlot;
            return folder;
        }

        internal static void Migrate(CustomSaveStorageModel storage) => ProfileFolder(storage, false);

        private static string LegacyIdentity(Dictionary<string, SaveData> slots)
        {
            using (var data = new MemoryStream())
            using (var writer = new BinaryWriter(data))
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                for (int i = 0; i < Capacity; i++)
                    if (slots.TryGetValue(SlotKey(i), out var slot))
                    {
                        writer.Write(i);
                        writer.Write(slot?.GetStringSelf() ?? string.Empty);
                    }
                writer.Flush();
                return BitConverter.ToString(sha.ComputeHash(data.ToArray()), 0, 16).Replace("-", "").ToLowerInvariant();
            }
        }

        private static string Folder(string profile) => Path.Combine(BEPFTU.Base.ModPaths.SaveFolder("BattleFormation"),
            "Slot" + GamePersistence.ActiveSlot.ToString(CultureInfo.InvariantCulture), profile);

        private static string SlotFile(string folder, int index) => Path.Combine(folder, SlotKey(index) + ".xml");

        private static void WriteXml(string path, string xml, bool overwrite)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                // The native legacy payload and XmlSerializer's StringWriter both declare UTF-16.
                File.WriteAllText(temp, xml, System.Text.Encoding.Unicode);
                if (overwrite && File.Exists(path)) File.Replace(temp, path, null);
                else
                {
                    try { File.Move(temp, path); }
                    catch (IOException) when (!overwrite && File.Exists(path)) { }
                }
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static string SlotKey(int index)
        {
            if (index < 0 || index >= Capacity) throw new ArgumentOutOfRangeException(nameof(index));
            return index.ToString(CultureInfo.InvariantCulture);
        }

        internal static FormationPreset Get(CustomSaveStorageModel storage, int index)
        {
            SlotKey(index);
            var folder = ProfileFolder(storage, false);
            if (folder == null) return null;
            var path = SlotFile(folder, index);
            if (!File.Exists(path)) return null;
            var xml = File.ReadAllText(path);
            if (CachedXml[index] == xml) return CachedPresets[index];
            FormationPreset preset;
            using (var reader = XmlReader.Create(new StringReader(xml),
                new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                preset = (FormationPreset)Serializer.Deserialize(reader);
            if (preset == null || preset.Members == null || preset.Members.Count == 0)
                throw new InvalidDataException("Empty formation in slot " + (index + 1));
            CachedPresets[index] = preset;
            CachedXml[index] = xml;
            return preset;
        }

        internal static Action Put(CustomSaveStorageModel storage, int index, FormationPreset preset)
        {
            SlotKey(index);
            string serialized;
            using (var writer = new StringWriter(CultureInfo.InvariantCulture))
            {
                Serializer.Serialize(writer, preset);
                serialized = writer.ToString();
            }
            string path = SlotFile(ProfileFolder(storage, true), index);
            string previous = File.Exists(path) ? File.ReadAllText(path) : null;
            WriteXml(path, serialized, overwrite: true);
            return () =>
            {
                if (previous == null) File.Delete(path);
                else WriteXml(path, previous, overwrite: true);
            };
        }
    }

    [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
    internal static class NewLibrary
    {
        private static void Postfix(LibraryModel __instance)
        {
            FormationStore.Reset(__instance.CustomStorage);
            GamePersistence.ActiveSlot = 1;
        }
    }
}
