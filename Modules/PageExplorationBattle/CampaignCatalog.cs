using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml.Serialization;
using GameSave;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    // Only the original rolls are stored here. Ruina owns the actual counts,
    // book instances, equipment and decks. Never grant items just by loading.
    internal static class CampaignCatalog
    {
        private const string Key = "bep.fairytechutil.exploration.campaign.v1";
        private static readonly XmlSerializer BookFormat = new XmlSerializer(typeof(GeneratedBook));
        private static readonly XmlSerializer CardFormat = new XmlSerializer(typeof(GeneratedCard));
        private static SaveData archive = new SaveData();
        internal static readonly Dictionary<int, BookXmlInfo> Books = new Dictionary<int, BookXmlInfo>();
        internal static readonly ExplorationCardCatalog Cards = new ExplorationCardCatalog();
        internal static bool Empty => Books.Count == 0 && Cards.Count == 0;

        internal static void Reset()
        {
            Books.Clear();
            Cards.Clear();
            archive = new SaveData();
        }

        internal static void Save(SaveData storage)
        {
            storage.GetDictionarySelf().Remove(Key);
            if (!Empty) storage.AddData(Key, archive.Copy());
        }

        internal static void Restore(SaveData storage)
        {
            Reset();
            var saved = storage?.GetData(Key);
            if (saved == null) return;
            if (saved.GetDataType() != SaveDataType.Dictionary) throw new InvalidDataException("Invalid campaign catalog.");
            foreach (var pair in saved.GetDictionarySelf())
            {
                var bytes = Convert.FromBase64String(pair.Value.GetStringSelf());
                if (pair.Key.StartsWith("B", StringComparison.Ordinal))
                {
                    var book = (GeneratedBook)ExplorationSave.Decompress(BookFormat, bytes);
                    if (pair.Key != Id(true, book.Id)) throw new InvalidDataException("Invalid key page ID.");
                    Books.Add(book.Id, book.ToXml());
                }
                else
                {
                    var page = (GeneratedCard)ExplorationSave.Decompress(CardFormat, bytes);
                    if (pair.Key != Id(false, page.Id)) throw new InvalidDataException("Invalid combat page ID.");
                    Cards.Add(page);
                }
            }
            archive = saved.Copy();
        }

        private static string Id(bool book, int id) =>
            (book ? "B" : "C") + id.ToString(CultureInfo.InvariantCulture);

        // A second copy shares the first copy's definition. Keep definitions even
        // after the last copy is consumed, since a recipe can still refer to it.
        internal static Action Register(GeneratedBook book, GeneratedCard card)
        {
            bool keyPage = book != null;
            int id = keyPage ? book.Id : card.Id;
            string key = Id(keyPage, id);
            if (!keyPage && Cards.ContainsKey(id)) return null;
            if (Books.ContainsKey(id) || Cards.ContainsKey(id)) throw new InvalidDataException("Duplicate campaign page ID.");
            byte[] bytes = keyPage ? ExplorationSave.Compress(BookFormat, book) : ExplorationSave.Compress(CardFormat, card);
            if (keyPage) Books.Add(id, book.ToXml());
            else Cards.Add(card);
            archive.AddData(key, new SaveData(Convert.ToBase64String(bytes)));
            return () =>
            {
                archive.GetDictionarySelf().Remove(key);
                if (keyPage) Books.Remove(id);
                else Cards.Remove(id);
            };
        }
    }
}
