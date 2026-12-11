using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using Mod;
using UnityEngine;

namespace BEPExMenu
{
    internal sealed class ManualCategory
    {
        private readonly XmlElement title;
        internal string Title => ExText.Label(title, allowLiteral: true);
        internal List<ManualEntry> Entries { get; }

        internal ManualCategory(XmlElement title, List<ManualEntry> entries)
        {
            this.title = title;
            Entries = entries;
        }
    }

    internal sealed class ManualEntry
    {
        private readonly XmlElement title;
        internal string Title => ExText.Label(title, allowLiteral: true);
        internal List<ManualPage> Pages { get; }

        internal ManualEntry(XmlElement title, List<ManualPage> pages)
        {
            this.title = title;
            Pages = pages;
        }
    }

    internal sealed class ManualPage
    {
        private readonly XmlElement text;
        private readonly XmlElement image;
        private readonly bool localizedImage;
        private readonly string root;
        private readonly string source;
        internal string Text => ExText.Label(text, allowLiteral: true);
        internal Sprite Image => ModImage.Load(root, localizedImage ? ExText.Label(image) : image?.InnerText, source);

        internal ManualPage(XmlElement text, XmlElement image, string root, string source)
        {
            this.text = text;
            this.image = image;
            localizedImage = image?.SelectSingleNode("*") != null;
            this.root = root;
            this.source = source;
        }
    }

    internal static class ManualCatalog
    {
        private static readonly Dictionary<string, List<ManualCategory>> byDirectory =
            new Dictionary<string, List<ManualCategory>>(StringComparer.OrdinalIgnoreCase);

        internal static List<ManualCategory> Categories()
        {
            var result = new List<ManualCategory>();
            var mods = Singleton<ModContentManager>.Instance.GetAllMods().Where(mod => mod.activated)
                .OrderBy(mod => mod.invInfo.workshopInfo.uniqueId, StringComparer.Ordinal);
            foreach (var mod in mods)
            {
                string root = mod.dirInfo.FullName;
                if (!byDirectory.TryGetValue(root, out var categories))
                    byDirectory[root] = categories = Load(root, mod.invInfo.workshopInfo.uniqueId);
                result.AddRange(categories);
            }
            foreach (var feature in BEPFTU.Base.Features.Active)
            {
                var root = BEPFTU.Base.ModPaths.ModRoot;
                var path = Path.Combine(root, "BEPFTU.ExtraManual", feature, "Manual.xml");
                if (!byDirectory.TryGetValue(path, out var categories))
                    byDirectory[path] = categories = Load(root, feature, path);
                result.AddRange(categories);
            }
            return result;
        }

        internal static void Reset() => byDirectory.Clear();

        private static List<ManualCategory> Load(string root, string owner, string file = null)
        {
            file = file ?? Path.Combine(root, "BEPFTU.ExtraManual", "Manual.xml");
            if (File.Exists(file))
            {
                string source = owner + " / " + file;
                try
                {
                    var doc = new XmlDocument { XmlResolver = null };
                    using (var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                        doc.Load(reader);
                    var manual = doc.DocumentElement;
                    if (manual == null || manual.Name != "Manual" || manual.GetAttribute("version") != "1")
                        throw new FormatException("Expected <Manual version=\"1\">.");
                    return ReadNamedChildren(manual, "Category", source, (category, categorySource) =>
                    {
                        var title = RequiredText(category, "Title");
                        var entries = ReadNamedChildren(category, "Entry", categorySource,
                            (entry, entrySource) => ReadEntry(entry, root, entrySource));
                        if (entries.Count == 0) throw new FormatException("Category requires at least one valid Entry.");
                        return new ManualCategory(title, entries);
                    });
                }
                catch (Exception e) { Debug.LogWarning("[B.E.P Ex Menu] " + source + ": " + e.Message); }
            }
            return new List<ManualCategory>();
        }

        private static List<T> ReadNamedChildren<T>(XmlElement parent, string tag, string source, Func<XmlElement, string, T> read)
        {
            var values = new List<T>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (XmlElement child in parent.SelectNodes(tag))
            {
                string id = child.GetAttribute("id").Trim();
                string childSource = source + " / " + tag + "[" + id + "]";
                try
                {
                    if (id.Length == 0 || ids.Contains(id)) throw new FormatException("Missing or duplicate id.");
                    values.Add(read(child, childSource));
                    ids.Add(id);
                }
                catch (Exception e) { Debug.LogWarning("[B.E.P Ex Menu] " + childSource + ": " + e.Message); }
            }
            return values;
        }

        private static ManualEntry ReadEntry(XmlElement entry, string root, string source)
        {
            var title = RequiredText(entry, "Title");
            var pages = new List<ManualPage>();
            int number = 0;
            foreach (XmlElement page in entry.SelectNodes("Page"))
            {
                string pageSource = source + " / Page[" + ++number + "]";
                try { pages.Add(new ManualPage(RequiredText(page, "Text"), page["Image"], root, pageSource)); }
                catch (FormatException e) { Debug.LogWarning("[B.E.P Ex Menu] " + pageSource + ": " + e.Message); }
            }
            if (pages.Count == 0) throw new FormatException("Entry requires at least one valid Page.");
            return new ManualEntry(title, pages);
        }

        private static XmlElement RequiredText(XmlElement parent, string tag)
        {
            var text = parent[tag];
            if (text == null || (string.IsNullOrWhiteSpace(text.GetAttribute("textId")) &&
                string.IsNullOrWhiteSpace(text["en"]?.InnerText) && ExText.Literal(text) == null))
                throw new FormatException(tag + " requires text, a textId or an English fallback.");
            return text;
        }
    }
}
