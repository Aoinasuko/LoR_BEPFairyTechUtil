using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using GameSave;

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
        private static SaveData profile, legacy;

        // Native CustomStorage persists across libraries and merges keys on load.
        // Only the incoming save identifies the current library's profile.
        internal static void Load(SaveData data)
        {
            var storage = data?.GetData("customStorage");
            profile = storage?.GetData(ProfileKey);
            legacy = storage?.GetData(LegacyKey);
            if (profile?.GetDataType() == SaveDataType.String && profile.GetStringSelf() == "") profile = null;
            if (legacy?.GetDataType() == SaveDataType.Dictionary && legacy.GetDictionarySelf().Count == 0) legacy = null;
            Array.Clear(CachedXml, 0, Capacity);
            Array.Clear(CachedPresets, 0, Capacity);
        }

        internal static void Save(SaveData data)
        {
            var storage = data.GetData("customStorage");
            if (storage == null && profile == null && legacy == null) return;
            if (storage == null) data.AddData("customStorage", storage = new SaveData());
            storage.GetDictionarySelf().Remove(LegacyKey);
            storage.GetDictionarySelf().Remove(ProfileKey);
            if (profile != null) storage.AddData(ProfileKey, profile);
            if (legacy != null) storage.AddData(LegacyKey, legacy);
        }

        private static string ProfileId()
        {
            if (profile == null) return null;
            string id = profile.GetStringSelf();
            if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("Invalid battle formation profile.");
            return id;
        }

        // Derive a stable identity if an older save has no profile yet. When both
        // formats exist the external preset may be newer than the embedded copy.
        internal static void Migrate(string root = null)
        {
            if (profile == null && legacy == null) return;
            if (legacy != null && legacy.GetDataType() != SaveDataType.Dictionary)
                throw new InvalidDataException("Invalid battle formation slots.");
            var slots = legacy?.GetDictionarySelf();
            var id = ProfileId() ?? LegacyIdentity(slots);
            string folder = Folder(id, root);
            if (slots != null)
            {
                foreach (var pair in slots)
                {
                    if (!int.TryParse(pair.Key, NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                        index < 0 || index >= Capacity || SlotKey(index) != pair.Key)
                        throw new InvalidDataException("Invalid battle formation slot.");
                    var path = SlotFile(folder, index);
                    if (Read(path, index, out string xml) == null)
                    {
                        xml = pair.Value?.GetStringSelf() ?? throw new InvalidDataException("Invalid embedded formation.");
                        Parse(xml, index);
                    }
                    WriteCopies(path, xml);
                }
                // A failed or incomplete migration keeps both original keys for retry.
                profile = new SaveData(id);
                legacy = null;
            }

            // The previous external format had one copy per slot and no backup.
            for (int index = 0; index < Capacity; ++index)
            {
                var path = SlotFile(folder, index);
                var backup = Path.ChangeExtension(path, ".bak");
                if (File.Exists(path) && !File.Exists(backup) && Read(path, index, out string xml) != null)
                    WriteXml(backup, xml);
            }
        }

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

        private static string Folder(string id, string root) => Path.Combine(root ?? BEPFTU.Base.ModPaths.SaveFolder("BattleFormation"),
            "Slot" + GamePersistence.ActiveSlot.ToString(CultureInfo.InvariantCulture), id);

        private static string SlotFile(string folder, int index) => Path.Combine(folder, SlotKey(index) + ".xml");

        private static Action WriteCopies(string path, string xml)
        {
            string backup = Path.ChangeExtension(path, ".bak");
            string previous = File.Exists(path) ? File.ReadAllText(path) : null;
            string previousBackup = File.Exists(backup) ? File.ReadAllText(backup) : null;
            if (previousBackup != xml) WriteXml(backup, xml);
            try
            {
                if (previous != xml) WriteXml(path, xml);
            }
            catch
            {
                if (previousBackup != xml) WriteXml(backup, previousBackup);
                throw;
            }
            return () =>
            {
                if (previous != xml) WriteXml(path, previous);
                if (previousBackup != xml) WriteXml(backup, previousBackup);
            };
        }

        private static void WriteXml(string path, string xml)
        {
            if (xml == null) { File.Delete(path); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                // The native legacy payload and XmlSerializer's StringWriter both declare UTF-16.
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, System.Text.Encoding.Unicode))
                {
                    writer.Write(xml);
                    writer.Flush();
                    stream.Flush(true);
                }
                if (File.ReadAllText(temp) != xml) throw new IOException("Formation verification failed.");
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static string SlotKey(int index)
        {
            if (index < 0 || index >= Capacity) throw new ArgumentOutOfRangeException(nameof(index));
            return index.ToString(CultureInfo.InvariantCulture);
        }

        internal static FormationPreset Get(int index, string root = null)
        {
            string key = SlotKey(index);
            string id = ProfileId();
            if (id == null && legacy == null) return null;
            // A migration error in another slot should not hide readable presets.
            if (id == null) id = LegacyIdentity(legacy.GetDictionarySelf());
            var preset = Read(SlotFile(Folder(id, root), index), index, out _);
            if (preset != null || legacy?.GetData(key) == null) return preset;
            return Parse(legacy.GetData(key).GetStringSelf() ?? throw new InvalidDataException("Invalid embedded formation."), index);
        }

        private static FormationPreset Read(string path, int index, out string xml)
        {
            string backup = Path.ChangeExtension(path, ".bak");
            xml = null;
            if (!File.Exists(path) && !File.Exists(backup)) return null;
            try { return Parse(xml = File.ReadAllText(path), index); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                e is InvalidDataException || e is InvalidOperationException || e is XmlException)
            {
                if (!File.Exists(backup)) throw;
                return Parse(xml = File.ReadAllText(backup), index);
            }
        }

        private static FormationPreset Parse(string xml, int index)
        {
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

        internal static Action Put(int index, FormationPreset preset, string root = null)
        {
            SlotKey(index);
            if (legacy != null) Migrate(root);
            string serialized;
            using (var writer = new StringWriter(CultureInfo.InvariantCulture))
            {
                Serializer.Serialize(writer, preset);
                serialized = writer.ToString();
            }
            string id = ProfileId() ?? Guid.NewGuid().ToString("N");
            string path = SlotFile(Folder(id, root), index);
            var previous = profile;
            var rollback = WriteCopies(path, serialized);
            profile = new SaveData(id);
            return () =>
            {
                profile = previous;
                rollback();
            };
        }
    }
}
