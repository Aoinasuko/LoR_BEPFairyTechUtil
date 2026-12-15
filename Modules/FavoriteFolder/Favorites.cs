using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using BEPFTU.Base;
using GameSave;
using HarmonyLib;
using UnityEngine;

namespace BEPFTU.FavoriteFolder
{
    // Combat pages stack by LorId. Key pages with the same LorId can have
    // different decks and passive attributions, so keep their inventory IDs too.
    internal sealed class FavoriteCatalog
    {
        private readonly Dictionary<(LorId Id, int Instance), int> pages;
        private readonly string[] names = new string[Favorites.Count];

        internal FavoriteCatalog()
        {
            pages = new Dictionary<(LorId, int), int>();
        }

        private FavoriteCatalog(FavoriteCatalog source, string[] labels)
        {
            pages = new Dictionary<(LorId, int), int>(source.pages);
            for (int i = 0; i < names.Length; i++) names[i] = CleanName(labels[i]);
        }

        private static string CleanName(string value)
        {
            var name = (value ?? "").Trim();
            if (name.Length > Favorites.MaxNameLength || name.Contains("\r") || name.Contains("\n"))
                throw new InvalidDataException("Invalid favorite folder name.");
            return XmlConvert.VerifyXmlChars(name);
        }

        internal string Name(int number) => names[number - 1] ?? "";

        internal int Folder(LorId id, int instance) =>
            pages.TryGetValue((id, instance), out var number) ? number : 0;

        internal FavoriteCatalog Update(LorId id, int instance, int number, string[] labels)
        {
            if (id == null || instance < 0 || number < 0 || number > Favorites.Count || labels.Length != names.Length)
                throw new ArgumentException("Invalid favorite assignment.");
            var next = new FavoriteCatalog(this, labels);
            if (number == 0) next.pages.Remove((id, instance));
            else next.pages[(id, instance)] = number;
            return next;
        }

        internal static FavoriteCatalog Load(string path)
        {
            var result = new FavoriteCatalog();
            if (!File.Exists(path)) return result;
            var xml = new XmlDocument { XmlResolver = null };
            var settings = new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit };
            using (var reader = XmlReader.Create(path, settings)) xml.Load(reader);
            var root = xml.DocumentElement;
            if (root?.Name != "FavoriteFolders" || root.GetAttribute("version") != "1")
                throw new InvalidDataException("Unrecognized favorite folders file.");
            foreach (XmlElement folder in root.SelectNodes("Folder"))
            {
                int number = XmlConvert.ToInt32(folder.GetAttribute("number"));
                if (number < 1 || number > Favorites.Count || result.names[number - 1] != null)
                    throw new InvalidDataException("Invalid or duplicate favorite folder.");
                result.names[number - 1] = CleanName(folder.GetAttribute("name"));
                foreach (XmlElement page in folder.SelectNodes("Card|Book"))
                {
                    var id = new LorId(page.GetAttribute("package"), XmlConvert.ToInt32(page.GetAttribute("id")));
                    int instance = 0;
                    if (page.Name == "Book")
                    {
                        instance = XmlConvert.ToInt32(page.GetAttribute("instance"));
                        if (instance <= 0) throw new InvalidDataException("Invalid Key Page instance.");
                    }
                    result.pages.Add((id, instance), number);
                }
            }
            return result;
        }

        internal void Save(string path)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var xml = XmlWriter.Create(temp, new XmlWriterSettings { Indent = true }))
                {
                    xml.WriteStartElement("FavoriteFolders");
                    xml.WriteAttributeString("version", "1");
                    for (int n = 1; n <= Favorites.Count; n++)
                    {
                        xml.WriteStartElement("Folder");
                        xml.WriteAttributeString("number", XmlConvert.ToString(n));
                        xml.WriteAttributeString("name", Name(n));
                        foreach (var entry in pages)
                        {
                            if (entry.Value != n) continue;
                            var page = entry.Key;
                            xml.WriteStartElement(page.Instance == 0 ? "Card" : "Book");
                            xml.WriteAttributeString("package", page.Id.packageId);
                            xml.WriteAttributeString("id", XmlConvert.ToString(page.Id.id));
                            if (page.Instance != 0) xml.WriteAttributeString("instance", XmlConvert.ToString(page.Instance));
                            xml.WriteEndElement();
                        }
                        xml.WriteEndElement();
                    }
                    xml.WriteEndElement();
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    internal static class Favorites
    {
        internal const int Count = 10, MaxNameLength = 24;
        private static int slot = 1;
        private static bool exploration;
        private static FavoriteCatalog current;
        private static string file;

        internal static bool Japanese => TextDataModel.CurrentLanguage == "jp";
        internal static string Name(int number) => Current.Name(number);
        internal static string DefaultName => Japanese ? "お気に入り" : "Favorites";
        internal static string Label(int number)
        {
            string name = Name(number);
            return number.ToString("00", CultureInfo.InvariantCulture) + "  " + (name.Length == 0 ? DefaultName : name);
        }

        internal static int Folder(BookModel book) => book?.ClassInfo != null && book.instanceId > 0
            ? Current.Folder(book.BookId, book.instanceId) : 0;
        internal static int Folder(DiceCardItemModel card) => card?.ClassInfo != null
            ? Current.Folder(card.GetID(), 0) : 0;

        private static FavoriteCatalog Current
        {
            get
            {
                if (current == null || exploration != ExplorationServices.Active) Reload();
                return current;
            }
        }

        private static bool StorageError(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is XmlException || e is InvalidDataException || e is ArgumentException || e is FormatException ||
            e is OverflowException;

        internal static void Reload()
        {
            exploration = ExplorationServices.Active;
            try
            {
                file = Path.Combine(ModPaths.SaveFolder("FavoriteFolder"), "Slot" +
                    slot.ToString(CultureInfo.InvariantCulture) + (exploration ? ".Exploration.xml" : ".xml"));
                current = FavoriteCatalog.Load(file);
            }
            catch (Exception e) when (StorageError(e))
            {
                // Keep the library usable, but never replace a file we couldn't read.
                Debug.LogWarning("[BEPFTU.FavoriteFolder] " + file + " " + e.Message);
                current = new FavoriteCatalog();
                file = null;
            }
        }

        internal static bool TrySave(LorId id, int instance, int number, string[] labels)
        {
            try
            {
                var next = Current.Update(id, instance, number, labels);
                if (file == null) return false;
                next.Save(file);
                current = next;
                return true;
            }
            catch (Exception e) when (StorageError(e))
            {
                Debug.LogWarning("[BEPFTU.FavoriteFolder] " + file + " " + e.Message);
                return false;
            }
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
        private static class NewLibrary
        {
            private static void Prefix() { slot = 1; current = null; }
        }

        [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.LoadPlayDataFromSaveFile))]
        private static class LoadedSlot
        {
            private static void Prefix(int slot, ref Action<bool> callback)
            {
                var original = callback;
                callback = success =>
                {
                    if (success) { Favorites.slot = slot; current = null; }
                    original(success);
                };
            }
        }
    }
}
