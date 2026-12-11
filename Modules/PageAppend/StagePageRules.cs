using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using HarmonyLib;
using Mod;
using UnityEngine;

namespace BEPPageAppend
{
    [Flags]
    internal enum StagePageKind { None = 0, InscribedCombat = 1, FusedKey = 2, ForbiddenCombat = 4, ForbiddenKey = 8 }

    internal static class StagePageRules
    {
        private static readonly Dictionary<string, Dictionary<int, StagePageKind>> Packages =
            new Dictionary<string, Dictionary<int, StagePageKind>>(StringComparer.Ordinal);

        internal static StagePageKind For(LorId stage)
        {
            if (stage == null || !stage.IsWorkshop()) return StagePageKind.None;
            if (!Packages.TryGetValue(stage.packageId, out var rules))
            {
                var mod = Singleton<ModContentManager>.Instance.GetAllMods()?.FirstOrDefault(m => m.activated &&
                    m.invInfo?.workshopInfo?.uniqueId == stage.packageId);
                if (mod == null) return StagePageKind.None;
                rules = Load(mod.dirInfo.FullName,
                    message => Debug.LogWarning("[PageAppend] " + message));
                Packages.Add(stage.packageId, rules);
            }
            return rules.TryGetValue(stage.id, out var denied) ? denied : StagePageKind.None;
        }

        internal static Dictionary<int, StagePageKind> Load(string root, Action<string> warn)
        {
            var rules = new Dictionary<int, StagePageKind>();
            string path = Path.Combine(root, "BEPFTU.PageAppend", "StageRules.xml");
            if (!File.Exists(path)) return rules;
            try
            {
                var xml = new XmlDocument { XmlResolver = null };
                using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                    xml.Load(reader);
                var document = xml.DocumentElement;
                if (document?.Name != "StageRules" || document.GetAttribute("version") != "1")
                {
                    warn(path + ": expected <StageRules version=\"1\">.");
                    return rules;
                }
                foreach (XmlElement stage in document.SelectNodes("Stage"))
                {
                    if (!int.TryParse(stage.GetAttribute("id"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                        continue;
                    StagePageKind denied = StagePageKind.None;
                    foreach (XmlAttribute attr in stage.Attributes)
                    {
                        StagePageKind flag;
                        switch (attr.Name)
                        {
                            case "id": continue;
                            case "allowInscribedCombat": flag = StagePageKind.InscribedCombat; break;
                            case "allowFusedKey": flag = StagePageKind.FusedKey; break;
                            case "allowForbiddenCombat": flag = StagePageKind.ForbiddenCombat; break;
                            case "allowForbiddenKey": flag = StagePageKind.ForbiddenKey; break;
                            default:
                                warn(path + ", Stage " + id + ": unknown restriction " + attr.Name);
                                continue;
                        }
                        string value = attr.Value.Trim();
                        if (value == "0" || string.Equals(value, "false", StringComparison.OrdinalIgnoreCase)) denied |= flag;
                        else if (value != "1" && !string.Equals(value, "true", StringComparison.OrdinalIgnoreCase))
                            warn(path + ", Stage " + id + ": expected true or false for " + attr.Name + " (found " + attr.Value + ")");
                    }
                    rules[id] = denied;
                }
            }
            catch (Exception error) when (error is XmlException || error is IOException || error is UnauthorizedAccessException)
            {
                warn(path + ": " + error.Message);
            }
            return rules;
        }

        [HarmonyPatch(typeof(ModContentManager), nameof(ModContentManager.SetActiveContents))]
        private static class ModSelection
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix() => Packages.Clear();
        }
    }
}
