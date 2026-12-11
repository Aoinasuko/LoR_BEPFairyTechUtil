using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace BEPRaidBattle
{
    internal static class RaidText
    {
        private static string root;
        private static readonly Dictionary<string, Dictionary<string, string>> fallback =
            new Dictionary<string, Dictionary<string, string>>();

        internal static void Initialize(string directory)
        {
            root = directory;
            fallback.Clear();
        }

        internal static string Translation(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (TextDataModel.textDic.TryGetValue(id, out var value) && !string.IsNullOrWhiteSpace(value)) return value;
            // Startup errors can appear before Hermes has loaded the game dictionary.
            return id.StartsWith(Entry.PackageId + ".", StringComparison.Ordinal)
                ? Local(TextDataModel.CurrentLanguage, id) ?? Local("en", id) : null;
        }

        internal static string Get(string key, params object[] args)
        {
            string id = Entry.PackageId + "." + key;
            string value = Translation(id) ?? key;
            try { return string.Format(value.Replace("\\n", "\n"), args); }
            catch (FormatException) { return value; }
        }

        internal static string Local(string language, string id)
        {
            if (root == null || string.IsNullOrEmpty(language)) return null;
            if (!fallback.TryGetValue(language, out var values))
            {
                values = new Dictionary<string, string>();
                string path = Path.Combine(root, "LocalizeBase", language, "etc", "RaidBattle.xml");
                if (File.Exists(path))
                {
                    try
                    {
                        var document = new XmlDocument { XmlResolver = null };
                        using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                            document.Load(reader);
                        foreach (XmlElement item in document.SelectNodes("/localize/text"))
                            values[item.GetAttribute("id")] = item.InnerText;
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is XmlException)
                    {
                        UnityEngine.Debug.LogWarning("[B.E.P Raid Battle] " + path + ": " + e.Message);
                    }
                }
                fallback.Add(language, values);
            }
            return values.TryGetValue(id, out var text) ? text : null;
        }
    }
}
