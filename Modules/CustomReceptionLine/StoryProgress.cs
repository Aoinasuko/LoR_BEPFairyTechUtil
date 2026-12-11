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

namespace BEPFTU.CustomReceptionLine
{
    internal sealed class StoryProgress
    {
        private sealed class Line
        {
            internal bool BookUnlocked;
            internal readonly Dictionary<LorId, int> Clears = new Dictionary<LorId, int>();
        }

        private readonly Dictionary<string, Line> lines = new Dictionary<string, Line>(StringComparer.Ordinal);
        private string revision;

        private Line GetOrAdd(string id)
        {
            if (!lines.TryGetValue(id, out var line)) lines.Add(id, line = new Line());
            return line;
        }

        internal bool Unlocked(string id) => lines.TryGetValue(id, out var line) && line.BookUnlocked;

        internal void Unlock(string id)
        {
            var line = GetOrAdd(id);
            if (line.BookUnlocked) return;
            line.BookUnlocked = true;
            revision = null;
        }

        internal int Count(string id, LorId stage) =>
            lines.TryGetValue(id, out var line) && line.Clears.TryGetValue(stage, out var n) ? n : 0;

        internal int Record(string id, LorId stage)
        {
            var line = GetOrAdd(id);
            int count = checked(Count(id, stage) + 1);
            line.Clears[stage] = count;
            revision = null;
            return count;
        }

        // Publish an immutable snapshot before the matching native save is written.
        // A failed main-save write or restoring an older slot still refers to its own revision.
        internal string Save(string root, int slot)
        {
            if (lines.Count == 0) return null;
            string prefix = slot.ToString(CultureInfo.InvariantCulture) + ".";
            if (revision != null && revision.StartsWith(prefix, StringComparison.Ordinal) && File.Exists(SnapshotPath(root, revision)))
                return revision;
            string next = prefix + Guid.NewGuid().ToString("N");
            string file = SnapshotPath(root, next);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temporary = file + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Indent = true }))
                    {
                        writer.WriteStartElement("Story");
                        writer.WriteAttributeString("version", "1");
                        foreach (var pair in lines.OrderBy(p => p.Key, StringComparer.Ordinal))
                        {
                            writer.WriteStartElement("Line");
                            writer.WriteAttributeString("id", pair.Key);
                            writer.WriteAttributeString("bookUnlocked", XmlConvert.ToString(pair.Value.BookUnlocked));
                            foreach (var stage in pair.Value.Clears.OrderBy(p => p.Key.packageId, StringComparer.Ordinal).ThenBy(p => p.Key.id))
                            {
                                writer.WriteStartElement("Clear");
                                writer.WriteAttributeString("package", stage.Key.packageId);
                                writer.WriteAttributeString("stage", XmlConvert.ToString(stage.Key.id));
                                writer.WriteAttributeString("count", XmlConvert.ToString(stage.Value));
                                writer.WriteEndElement();
                            }
                            writer.WriteEndElement();
                        }
                        writer.WriteEndElement();
                    }
                    stream.Flush(true);
                }
                File.Move(temporary, file);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
            return revision = next;
        }

        internal static StoryProgress Load(string root, string revision)
        {
            var doc = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(SnapshotPath(root, revision), new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                doc.Load(reader);
            var top = doc.DocumentElement;
            if (top?.Name != "Story" || top.GetAttribute("version") != "1") throw new InvalidDataException("Invalid Story snapshot.");
            var result = new StoryProgress { revision = revision };
            foreach (XmlElement row in top.SelectNodes("*"))
            {
                string id = row.GetAttribute("id");
                if (row.Name != "Line" || string.IsNullOrWhiteSpace(id)) throw new InvalidDataException("Invalid Story line.");
                var line = new Line { BookUnlocked = XmlConvert.ToBoolean(row.GetAttribute("bookUnlocked")) };
                result.lines.Add(id, line);
                foreach (XmlElement clear in row.SelectNodes("*"))
                {
                    int stage = XmlConvert.ToInt32(clear.GetAttribute("stage"));
                    int count = XmlConvert.ToInt32(clear.GetAttribute("count"));
                    if (clear.Name != "Clear" || !clear.HasAttribute("package") || stage < 0 || count < 1)
                        throw new InvalidDataException("Invalid Story clear.");
                    line.Clears.Add(new LorId(clear.GetAttribute("package"), stage), count);
                }
            }
            return result;
        }

        private static string SnapshotPath(string root, string token)
        {
            var parts = (token ?? "").Split('.');
            if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int slot) ||
                parts[0] != slot.ToString(CultureInfo.InvariantCulture) || !Guid.TryParseExact(parts[1], "N", out _))
                throw new InvalidDataException("Invalid Story revision.");
            return Path.Combine(root, "slot-" + parts[0], parts[1] + ".xml");
        }
    }

    internal static class StorySave
    {
        private const string Key = "bep.fairytechutil.story.revision";
        internal static StoryProgress Current { get; private set; } = new StoryProgress();
        private static SaveData unreadable;

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
        private static class ResetLibrary
        {
            private static void Prefix()
            {
                StoryLine.ResetBattle();
                Current = new StoryProgress();
                unreadable = null;
            }
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.LoadFromSaveData))]
        private static class ReadLibrary
        {
            private static void Prefix(SaveData data)
            {
                StoryLine.ResetBattle();
                Current = new StoryProgress();
                unreadable = data.GetData("customStorage")?.GetData(Key);
                if (unreadable == null) return;
                try
                {
                    Current = StoryProgress.Load(ModPaths.SaveFolder("Story"), unreadable.GetStringSelf());
                    unreadable = null;
                }
                catch (Exception e)
                {
                    // Preserve the linked revision in subsequent saves so it can be restored.
                    Current = null;
                    Debug.LogError("[BEPFTU.CustomReceptionLine] Cannot read Story progress: " + e);
                }
            }
        }

        [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.SavePlayData))]
        private static class WriteLibrary
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Prefix(int slot, SaveData savedata)
            {
                var marker = unreadable;
                if (Current != null)
                {
                    string revision = Current.Save(ModPaths.SaveFolder("Story"), slot);
                    if (revision != null) marker = new SaveData(revision);
                }
                var storage = savedata.GetData("customStorage");
                if (storage == null && marker == null) return;
                if (storage == null) savedata.AddData("customStorage", storage = new SaveData());
                // The game reuses CustomStorage between libraries. Never inherit a stale link.
                storage.GetDictionarySelf().Remove(Key);
                if (marker != null) storage.AddData(Key, marker);
            }
        }
    }
}
