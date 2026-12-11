using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;

namespace BEPPageAppend
{
    internal static class L10n
    {
        internal const string Prefix = Entry.PackageId + ".";
        internal static event Action LanguageChanged;
        private static readonly Dictionary<string, Dictionary<string, string>> fallback =
            new Dictionary<string, Dictionary<string, string>>();
        private static bool listening;
        internal static void Initialize()
        {
            if (listening) return;
            DeviceOfHermes.Resource.TextModel.OnLoadLocalize += OnLocalized;
            listening = true;
        }

        private static void OnLocalized(string language)
        {
            // Refresh generated display names when Hermes observes a language reload.
            CompositionStore.RefreshAutomaticNames();
            EnemyPageCatalog.RefreshNames();
            LanguageChanged?.Invoke();
        }

        internal static string Get(string key)
        {
            string id = Prefix + key;
            string value;
            if (TextDataModel.textDic.TryGetValue(id, out value)) return value.Replace("\\n", "\n");

            // During startup Hermes may not yet have populated the native dictionary yet.
            string language = TextDataModel.CurrentLanguage;
            if (string.IsNullOrEmpty(language)) language = "en";
            if (LocalText(language).TryGetValue(id, out value) ||
                (language != "en" && LocalText("en").TryGetValue(id, out value))) return value;
            return id;
        }

        internal static string Format(string key, params object[] args)
        {
            var value = Get(key);
            try { return string.Format(CultureInfo.CurrentCulture, value, args); }
            catch (FormatException)
            {
                // An invalid placeholder in a translation must not interrupt crafting or save restoration.
                if (LocalText("en").TryGetValue(Prefix + key, out var english) && english != value)
                {
                    try { return string.Format(CultureInfo.CurrentCulture, english, args); }
                    catch (FormatException) { }
                }
                return value;
            }
        }

        private static Dictionary<string, string> LocalText(string language)
        {
            if (fallback.TryGetValue(language, out var texts)) return texts;
            texts = new Dictionary<string, string>(StringComparer.Ordinal);
            if (Entry.ModDirectory == null) return texts;
            string path = Path.Combine(Entry.ModDirectory, "LocalizeBase", language, "etc", "PageAppend.xml");
            if (File.Exists(path))
            {
                try
                {
                    var xml = new XmlDocument { XmlResolver = null };
                    using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                        xml.Load(reader);
                    foreach (XmlElement node in xml.SelectNodes("/localize/text"))
                        texts[node.GetAttribute("id")] = node.InnerText.Replace("\\n", "\n");
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is XmlException)
                {
                    UnityEngine.Debug.LogWarning("[PageAppend] Could not read " + path + ". " + error.Message);
                }
            }
            fallback[language] = texts;
            return texts;
        }
    }
}
