using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;

namespace BEPSaveBattleFormation
{
    internal static class L10n
    {
        private static readonly Dictionary<string, Dictionary<string, string>> Files =
            new Dictionary<string, Dictionary<string, string>>();

        internal static string Get(string key)
        {
            string id = Entry.PackageId + "." + key;
            if (TextDataModel.textDic.TryGetValue(id, out var text)) return text.Replace("\\n", "\n");
            string language = TextDataModel.CurrentLanguage;
            if (!string.IsNullOrEmpty(language) && Read(language).TryGetValue(id, out text)) return text;
            return Read("en").TryGetValue(id, out text) ? text : id;
        }

        internal static string Format(string key, params object[] args)
        {
            string format = Get(key);
            try { return string.Format(CultureInfo.CurrentCulture, format, args); }
            catch (FormatException) { return format; }
        }

        private static Dictionary<string, string> Read(string language)
        {
            if (Files.TryGetValue(language, out var texts)) return texts;
            texts = new Dictionary<string, string>(StringComparer.Ordinal);
            if (Entry.ModDirectory == null) return texts;
            var path = Path.Combine(Entry.ModDirectory, "LocalizeBase", language, "etc", "Formations.xml");
            if (File.Exists(path))
            {
                try
                {
                    var doc = new XmlDocument { XmlResolver = null };
                    using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                        doc.Load(reader);
                    foreach (XmlElement node in doc.SelectNodes("/localize/text"))
                        texts[node.GetAttribute("id")] = node.InnerText.Replace("\\n", "\n");
                }
                catch (Exception ex) when (ex is IOException || ex is XmlException || ex is UnauthorizedAccessException)
                {
                    UnityEngine.Debug.LogWarning("[SaveBattleFormation] " + path + " " + ex.Message);
                }
            }
            return Files[language] = texts;
        }
    }
}
