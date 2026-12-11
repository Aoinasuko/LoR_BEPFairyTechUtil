using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using UnityEngine;

namespace BEPExMenu
{
    internal static class ExText
    {
        private static readonly Dictionary<string, Dictionary<string, string>> fallback =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        private static string Translated(string id)
        {
            if (string.IsNullOrEmpty(id) || TextDataModel.textDic == null) return null;
            return TextDataModel.textDic.TryGetValue(id, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
        }

        internal static string Label(XmlElement label, bool allowLiteral = false)
        {
            string id = label.GetAttribute("textId");
            string language = TextDataModel.CurrentLanguage;
            var local = string.IsNullOrEmpty(language) ? null : label[language];
            return Translated(id) ?? NonBlank(local?.InnerText) ?? NonBlank(label["en"]?.InnerText)
                ?? (allowLiteral ? Literal(label) : null) ?? id;
        }

        internal static string Literal(XmlElement element) =>
            element.SelectSingleNode("*") == null ? NonBlank(element.InnerText) : null;

        private static string NonBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        internal static string Get(string key)
        {
            string id = Entry.PackageId + "." + key;
            return Translated(id) ?? Local(TextDataModel.CurrentLanguage, id) ?? Local("en", id) ?? key;
        }

        private static string Local(string language, string id)
        {
            if (string.IsNullOrEmpty(language) || string.IsNullOrEmpty(Entry.ModDirectory)) return null;
            if (!fallback.TryGetValue(language, out var values))
            {
                values = new Dictionary<string, string>(StringComparer.Ordinal);
                string path = Path.Combine(Entry.ModDirectory, "LocalizeBase", language, "etc", "ExMenu.xml");
                try
                {
                    if (File.Exists(path))
                    {
                        var document = new XmlDocument { XmlResolver = null };
                        using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                            document.Load(reader);
                        foreach (XmlElement element in document.SelectNodes("/localize/text"))
                            values[element.GetAttribute("id")] = element.InnerText;
                    }
                }
                catch (Exception e) { Debug.LogWarning("[B.E.P Ex Menu] " + path + ": " + e.Message); }
                fallback[language] = values;
            }
            return values.TryGetValue(id, out var value) ? value : null;
        }
    }
}
