using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using BEPFTU.Base;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    internal static class FormationShare
    {
        internal static bool Japanese => TextDataModel.CurrentLanguage == "jp";
        private const int MaxBytes = 16 * 1024 * 1024;
        internal static string Text(string jp, string en) => Japanese ? jp : en;

        internal sealed class ExportData
        {
            internal XmlDocument Document;
            internal HashSet<string> Required = new HashSet<string>(FormationDependencies.Framework, StringComparer.Ordinal);
            internal readonly SortedSet<string> RequiredFeatures = new SortedSet<string>(StringComparer.Ordinal) { "SimulationBattle" };
            internal Dictionary<string, string> Active;

            internal void Require(string id)
            {
                var feature = FormationDependencies.FeatureFor(id);
                if (feature != null) RequiredFeatures.Add(feature);
                else Add(Required, id);
            }
        }

        internal static ExportData Capture(SephirahType floor)
        {
            var data = new ExportData { Document = new XmlDocument { XmlResolver = null }, Active = FormationDependencies.ActiveTitles() };
            var root = data.Document.CreateElement("FloorFormation");
            root.SetAttribute("version", "1");
            data.Document.AppendChild(root);
            using (var composition = new FormationComposition(data.Document, data.Require))
            {
                root.AppendChild(FormationRoster.Export(data.Document, floor, data.Require, composition));
                if (composition.Recipes.HasChildNodes) root.AppendChild(composition.Recipes);
            }
            FormationDependencies.Expand(data.Required, data.Active, data.RequiredFeatures);
            CheckFeatures(data.RequiredFeatures);
            CheckActive(data.Required, data.Active, data.Active);
            return data;
        }

        private static void Add(HashSet<string> ids, string id)
        {
            if (!string.IsNullOrWhiteSpace(id) && LorId.IsModId(id)) ids.Add(id);
        }

        internal static void Export(SephirahType floor, string path, IEnumerable<string> additionalModIds)
        {
            Save(Capture(floor), path, additionalModIds);
        }

        internal static void Save(ExportData data, string path, IEnumerable<string> additionalModIds)
        {
            var ids = new HashSet<string>(data.Required, StringComparer.Ordinal);
            foreach (var extra in additionalModIds ?? Enumerable.Empty<string>()) Add(ids, extra);
            var features = new SortedSet<string>(data.RequiredFeatures, StringComparer.Ordinal);
            FormationDependencies.Expand(ids, data.Active, features);
            CheckFeatures(features);
            CheckActive(ids, data.Active, data.Active);
            var doc = data.Document;
            var root = doc.DocumentElement;
            if (root["RequiredMods"] != null) root.RemoveChild(root["RequiredMods"]);
            var manifest = doc.CreateElement("RequiredMods");
            root.PrependChild(manifest);
            manifest.SetAttribute("features", string.Join(" ", features));
            var lines = new List<string> { Text("【必要MOD】", "Required mods") };
            foreach (var id in ids.OrderBy(x => x, StringComparer.Ordinal))
            {
                var mod = doc.CreateElement("Mod");
                mod.SetAttribute("id", id);
                mod.SetAttribute("name", data.Active[id]);
                manifest.AppendChild(mod);
                lines.Add("・" + data.Active[id] + " (" + id + ")");
            }

            lines.Add(Text("【使用機能設定】", "Required features"));
            lines.Add(string.Join(", ", features.Select(FeatureName)));
            var destination = Path.GetFullPath(path);
            string temp = Path.Combine(Path.GetDirectoryName(destination), ".formation-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
                    using (var writer = XmlWriter.Create(file, settings)) doc.Save(writer);
                    if (file.Length > MaxBytes) throw new InvalidDataException(Text("編成ファイルが大きすぎます。", "The formation is too large."));
                }
                if (File.Exists(destination)) File.Replace(temp, destination, null);
                else File.Move(temp, destination);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            GUIUtility.systemCopyBuffer = string.Join(Environment.NewLine, lines);
        }

        // Materialize only content already installed by the recipient. Imported paths and executable code
        // are never part of a formation. Validation precedes reception start and cleanup owns transient cards.
        internal static void Import(string path)
        {
            var doc = new XmlDocument { XmlResolver = null };
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxBytes };
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > MaxBytes) throw new InvalidDataException(Text("編成ファイルが大きすぎます。", "The formation is too large."));
                using (var reader = XmlReader.Create(stream, settings)) doc.Load(reader);
            }
            var root = doc.DocumentElement;
            if (root?.Name != "FloorFormation" || root.GetAttribute("version") != "1" ||
                root.SelectNodes("Roster").Count != 1 || root.SelectNodes("RequiredMods").Count != 1 || root.SelectNodes("Recipes").Count > 1)
                throw new InvalidDataException(Text("対応する模擬戦の編成ファイルを選んでください。", "Select a supported floor formation file."));

            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (XmlElement mod in root["RequiredMods"].SelectNodes("Mod"))
            {
                var id = mod.GetAttribute("id");
                if (string.IsNullOrWhiteSpace(id) || names.ContainsKey(id))
                    throw new InvalidDataException(Text("必要MODのIDが不正です。", "Invalid required mod ID."));
                names.Add(id, mod.GetAttribute("name"));
            }
            var active = FormationDependencies.ActiveTitles();
            var features = root["RequiredMods"].GetAttribute("features").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            CheckFeatures(features);
            CheckActive(names.Keys, active, names);
            var composition = new FormationComposition(doc, id =>
            {
                var feature = FormationDependencies.FeatureFor(id);
                if (feature != null) CheckFeatures(new[] { feature });
                else if (LorId.IsModId(id)) CheckActive(new[] { id }, active, names);
            }, root["Recipes"]);
            try
            {
                var stage = FormationRoster.Import(root["Roster"], composition);
                Reception.StartImported(stage, composition);
            }
            catch
            {
                composition.Dispose();
                throw;
            }
        }

        internal static string FeatureName(string id)
        {
            var feature = Features.All.FirstOrDefault(f => f.Id == id);
            return feature == null ? id : Text(feature.Japanese, feature.English) + " (" + id + ")";
        }

        internal static void CheckFeatures(IEnumerable<string> ids)
        {
            var missing = ids.Distinct().Where(id => !Features.IsActive(id)).Select(FeatureName).ToArray();
            if (missing.Length != 0)
                throw new InvalidDataException(Text("使用機能設定で次の機能を有効にし、ゲームを再起動してください。",
                    "Enable the following features and restart the game.") + Environment.NewLine + string.Join(Environment.NewLine, missing));
        }

        private static void CheckActive(IEnumerable<string> ids, Dictionary<string, string> active, Dictionary<string, string> names)
        {
            var missing = ids.Where(id => !active.ContainsKey(id)).Select(id =>
                names.TryGetValue(id, out var name) && !string.IsNullOrWhiteSpace(name) ? name + " (" + id + ")" : id).ToArray();
            if (missing.Length != 0)
                throw new InvalidDataException(Text("次のMODを有効にしてください。", "Enable the following mods.") +
                    Environment.NewLine + string.Join(Environment.NewLine, missing));
        }
    }
}
