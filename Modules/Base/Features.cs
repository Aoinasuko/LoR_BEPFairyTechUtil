using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using UnityEngine;

namespace BEPFTU.Base
{
    public sealed class Feature
    {
        public string Id { get; internal set; }
        public string Dll { get; internal set; }
        public bool Required { get; internal set; }
        public bool DefaultEnabled { get; internal set; }
        public bool Hidden { get; internal set; }
        public string RequiresMod { get; internal set; }
        public string Japanese { get; internal set; }
        public string English { get; internal set; }
        internal string[] Dependencies { get; set; }
    }

    public static class Features
    {
        private static List<Feature> catalog;
        private static HashSet<string> selected;
        private static readonly HashSet<string> active = new HashSet<string>(StringComparer.Ordinal);
        private static string settingsFile;
        public static IEnumerable<Feature> All => catalog.AsReadOnly();
        public static IEnumerable<Feature> Visible => catalog.Where(f => !f.Hidden);
        public static IEnumerable<string> Active => catalog.Where(f => active.Contains(f.Id)).Select(f => f.Id);
        public static bool IsActive(string id) => active.Contains(id);
        public static bool IsEnabled(string id) => selected.Contains(id);
        internal static void Loaded(string id) => active.Add(id);

        internal static XmlElement ReadXml(string path)
        {
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                document.Load(reader);
            return document.DocumentElement;
        }

        internal static void Initialize(string manifest, string settings)
        {
            var root = ReadXml(manifest);
            if (root?.Name != "Features" || root.GetAttribute("version") != "1")
                throw new InvalidDataException("Invalid feature manifest: " + manifest);

            catalog = root.SelectNodes("Feature").Cast<XmlElement>().Select(x => new Feature {
                Id = ModPaths.FileName(x.GetAttribute("id")),
                Dll = ModPaths.FileName(x.GetAttribute("dll")),
                Japanese = x.GetAttribute("jp"), English = x.GetAttribute("en"),
                Required = x.HasAttribute("required") && XmlConvert.ToBoolean(x.GetAttribute("required")),
                DefaultEnabled = !x.HasAttribute("defaultEnabled") || XmlConvert.ToBoolean(x.GetAttribute("defaultEnabled")),
                Hidden = x.HasAttribute("hidden") && XmlConvert.ToBoolean(x.GetAttribute("hidden")),
                RequiresMod = x.GetAttribute("requiresMod").Trim(),
                Dependencies = x.GetAttribute("requires").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
            }).ToList();
            var byId = catalog.ToDictionary(f => f.Id);
            if (!byId["Base"].Required || !byId["ExtraMenu"].Required ||
                byId["Base"].Dll != "BEPFTU.Base.dll" ||
                catalog.Select(f => f.Dll).Distinct(StringComparer.OrdinalIgnoreCase).Count() != catalog.Count)
                throw new InvalidDataException("Invalid mandatory features or duplicate DLL.");
            var order = new List<Feature>();
            var seen = new HashSet<string>();
            var visiting = new HashSet<string>();
            foreach (var f in catalog) Visit(f, byId, seen, visiting, order);
            LoadOrder = order;
            settingsFile = settings;
            var choices = new Dictionary<string, bool>();
            if (File.Exists(settings))
            {
                try { choices = ReadSettings(settings); }
                catch (Exception error)
                {
                    Debug.LogWarning("[BEPFTU] " + settings + ": " + error.Message);
                    if (File.Exists(settings + ".bak"))
                    {
                        try { choices = ReadSettings(settings + ".bak"); }
                        catch (Exception backupError) { Debug.LogWarning("[BEPFTU] " + settings + ".bak: " + backupError.Message); }
                    }
                }
            }
            // Older selections have no entry for newly installed features. Hidden modules
            // are always controlled by the manifest, even with a stale selection file.
            selected = new HashSet<string>(catalog.Where(f => f.Hidden ||
                (choices.TryGetValue(f.Id, out var enabled) ? enabled : f.DefaultEnabled)).Select(f => f.Id));
            // If an edited setting disables a prerequisite, skip its dependents as well.
            foreach (var f in order)
                if (f.Dependencies.Any(d => !selected.Contains(d))) selected.Remove(f.Id);
            foreach (var f in catalog.Where(x => x.Required)) Enable(f, selected);
        }

        private static Dictionary<string, bool> ReadSettings(string path)
        {
            var root = ReadXml(path);
            if (root?.Name != "Selection" || root.GetAttribute("version") != "1")
                throw new InvalidDataException("Invalid selection file: " + path);
            var result = new Dictionary<string, bool>();
            foreach (var item in root.SelectNodes("Feature").Cast<XmlElement>())
            {
                string id = item.GetAttribute("id");
                bool enabled = XmlConvert.ToBoolean(item.GetAttribute("enabled"));
                // Preserve the existing rule that a disabled entry wins over a duplicate.
                if (!enabled || !result.ContainsKey(id)) result[id] = enabled;
            }
            return result;
        }

        private static IEnumerable<Feature> LoadOrder { get; set; }

        // Hermes runs before other mods' initializers. Match the activated package IDs
        // before loading any DLLs, leaving next launch's preferences independent.
        internal static IEnumerable<Feature> ForLoading(IEnumerable<string> activatedMods)
        {
            var mods = new HashSet<string>(activatedMods, StringComparer.Ordinal);
            var available = new HashSet<string>(StringComparer.Ordinal);
            foreach (var feature in LoadOrder)
            {
                if (!IsEnabled(feature.Id) ||
                    (feature.RequiresMod.Length != 0 && !mods.Contains(feature.RequiresMod)) ||
                    !feature.Dependencies.All(available.Contains)) continue;
                available.Add(feature.Id);
                if (feature.Id != "Base") yield return feature;
            }
        }

        private static void Visit(Feature f, Dictionary<string, Feature> byId, HashSet<string> seen,
            HashSet<string> visiting, List<Feature> order)
        {
            if (seen.Contains(f.Id)) return;
            if (!f.Dll.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || !visiting.Add(f.Id))
                throw new InvalidDataException("Invalid DLL or cyclic dependency: " + f.Id);
            foreach (var id in f.Dependencies) Visit(byId[id], byId, seen, visiting, order);
            visiting.Remove(f.Id);
            seen.Add(f.Id);
            order.Add(f);
        }

        private static void Enable(Feature feature, HashSet<string> result)
        {
            result.Add(feature.Id);
            foreach (string dependency in feature.Dependencies) Enable(catalog.First(f => f.Id == dependency), result);
        }

        public static void SetEnabled(string id, bool enabled)
        {
            var feature = catalog.First(f => f.Id == id);
            if (feature.Required || feature.Hidden || IsEnabled(id) == enabled) return;
            var next = new HashSet<string>(selected);
            if (enabled) Enable(feature, next);
            else
            {
                next.Remove(id);
                foreach (var f in LoadOrder)
                    if (f.Dependencies.Any(d => !next.Contains(d))) next.Remove(f.Id);
                if (catalog.Any(f => f.Required && !next.Contains(f.Id)))
                    throw new InvalidOperationException("Required by a mandatory feature: " + id);
            }
            string temp = settingsFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var writer = XmlWriter.Create(temp, new XmlWriterSettings { Indent = true }))
                {
                    writer.WriteStartElement("Selection");
                    writer.WriteAttributeString("version", "1");
                    foreach (var f in Visible)
                    {
                        writer.WriteStartElement("Feature");
                        writer.WriteAttributeString("id", f.Id);
                        writer.WriteAttributeString("enabled", XmlConvert.ToString(next.Contains(f.Id)));
                        writer.WriteEndElement();
                    }
                    writer.WriteEndElement();
                }
                if (File.Exists(settingsFile)) File.Replace(temp, settingsFile, settingsFile + ".bak");
                else File.Move(temp, settingsFile);
                selected = next;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
