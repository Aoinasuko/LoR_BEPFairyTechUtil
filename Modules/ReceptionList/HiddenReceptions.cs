using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using Mod;

namespace BEPFTU.ReceptionList
{
    internal static class HiddenReceptions
    {
        private static readonly HashSet<LorId> Hidden = new HashSet<LorId>();

        // The native StageClassInfo deserializer discards extension elements.
        // Read the same file once when the selected mods have finished loading.
        internal static void Reload(IEnumerable<ModContentInfo> mods, Action<string> warn)
        {
            Hidden.Clear();
            foreach (var mod in mods)
            {
                if (!mod.activated) continue;
                string package = mod.invInfo?.workshopInfo?.uniqueId;
                string file = mod.invInfo?.fileInfo?.stageFile?.relativePath;
                if (string.IsNullOrWhiteSpace(package) || string.IsNullOrWhiteSpace(file)) continue;
                try
                {
                    string path = Path.Combine(mod.dirInfo.FullName, file.TrimStart('/', '\\'));
                    if (!File.Exists(path)) continue;
                    var xml = new XmlDocument { XmlResolver = null };
                    var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                    using (var reader = XmlReader.Create(path, settings)) xml.Load(reader);
                    foreach (XmlElement stage in xml.SelectNodes("/StageXmlRoot/Stage[HideFromReceptionList]"))
                    {
                        if (!int.TryParse(stage.GetAttribute("id"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                            continue;
                        string value = stage["HideFromReceptionList"].InnerText.Trim();
                        if (value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase))
                            Hidden.Add(new LorId(package, id));
                        else if (value != "0" && !value.Equals("false", StringComparison.OrdinalIgnoreCase))
                            warn($"[BEPFTU.ReceptionList] {path}, Stage {id}: expected true or false for HideFromReceptionList.");
                    }
                }
                catch (Exception e) when (e is IOException || e is XmlException || e is ArgumentException || e is UnauthorizedAccessException)
                {
                    warn($"[BEPFTU.ReceptionList] {package} {file}: {e.Message}");
                }
            }
        }

        // Each open adds the visible stage IDs to its own copy for deduplication.
        internal static HashSet<LorId> ForList() => new HashSet<LorId>(Hidden);
    }
}
