using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml.Serialization;
using BEPFTU.Base;
using BEPPageAppend;
using GameSave;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    // Only the original rolls are stored here. Ruina owns the actual counts,
    // book instances, equipment and decks. Never grant items just by loading.
    internal static class CampaignCatalog
    {
        internal const string LegacyKey = "bep.fairytechutil.exploration.campaign.v1";
        internal const string Key = "bep.fairytechutil.exploration.campaign.v2";
        private const string Root = "ExplorationCampaign";
        private static string Folder => Path.Combine(ModPaths.SaveFolder("PageExplorationBattle"), "Campaign");
        private static SaveData unreadableRevision, unreadableLegacy;
        private static readonly XmlSerializer BookFormat = new XmlSerializer(typeof(GeneratedBook));
        private static readonly XmlSerializer CardFormat = new XmlSerializer(typeof(GeneratedCard));
        private static SaveData archive = new SaveData();
        internal static readonly Dictionary<int, BookXmlInfo> Books = new Dictionary<int, BookXmlInfo>();
        internal static readonly ExplorationCardCatalog Cards = new ExplorationCardCatalog();
        internal static bool Empty => Books.Count == 0 && Cards.Count == 0;
        internal static bool Unavailable => unreadableRevision != null || unreadableLegacy != null;

        internal static void Reset()
        {
            Books.Clear();
            Cards.Clear();
            archive = new SaveData();
            unreadableRevision = unreadableLegacy = null;
        }

        internal static void Save(SaveData storage, int slot, string folder = null)
        {
            // Write and verify before changing the outgoing link. A failed transfer
            // rolls back both the item and its definition in PageTransfer.Commit.
            var marker = unreadableRevision;
            if (!Unavailable && !Empty)
                marker = new SaveData(Sidecar.WriteTo(folder ?? Folder, slot, archive, Root));
            storage.GetDictionarySelf().Remove(Key);
            storage.GetDictionarySelf().Remove(LegacyKey);
            if (marker != null) storage.AddData(Key, marker);
            if (unreadableLegacy != null) storage.AddData(LegacyKey, unreadableLegacy);
        }

        internal static Exception Restore(SaveData storage, string folder = null)
        {
            Reset();
            var marker = storage?.GetData(Key);
            var legacy = storage?.GetData(LegacyKey);
            if (marker == null && legacy == null) return null;
            try
            {
                var saved = marker == null ? legacy :
                    Sidecar.ReadFrom(folder ?? Folder, marker.GetStringSelf(), Root);
                Decode(saved);
                return null;
            }
            catch (Exception error)
            {
                // No partial registrations, and never overwrite an unreadable catalog.
                Reset();
                unreadableRevision = marker;
                unreadableLegacy = legacy;
                return error;
            }
        }

        private static void Decode(SaveData saved)
        {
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
            if (Unavailable)
                throw new InvalidOperationException("本編の持ち出しページの保存データを復元してからもう一度お試しください。");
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
