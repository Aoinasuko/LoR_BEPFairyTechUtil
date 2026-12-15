using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BEPFTU.Base;
using GameSave;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPPageAppend
{
    internal static class SaveProjection
    {
        internal const string LegacyRecipes = PageProtection.AppendId + ".recipes.v1";
        internal const string OriginalRecipes = PageProtection.LegacyAppendId + ".recipes.v1";
        private static readonly string[] DeckKeys = { "deck", "deck2", "deck3", "deck4" };
        private static readonly Dictionary<int, int> UnavailableStock = new Dictionary<int, int>();
        private static readonly AccessTools.FieldRef<SaveManager, Dictionary<int, string>> ReversePackages =
            typeof(SaveManager).FieldRefAccess<Dictionary<int, string>>("_packageIdTableReverse");

        internal static void Reset()
        {
            UnavailableStock.Clear();
            PageProtection.ClearAppendPages();
        }

        internal static Action RemoveUnavailable(int slot)
        {
            if (!UnavailableStock.TryGetValue(slot, out int count)) return null;
            UnavailableStock.Remove(slot);
            return () => UnavailableStock[slot] = count;
        }

        internal static SaveData EmbeddedRecipes(SaveData custom)
        {
            return custom?.GetData(LegacyRecipes) ?? custom?.GetData(OriginalRecipes);
        }

        internal static bool HasGeneratedPackage(SaveData root)
        {
            var table = root?.GetData("packageIdTable");
            return table?.GetData(PageProtection.AppendId) != null || table?.GetData(PageProtection.LegacyAppendId) != null;
        }

        // At the Steam save boundary the package table has already been written into this snapshot.
        internal static SaveData Extract(SaveData root)
        {
            var packages = new PackageIds(root);
            var counts = new Dictionary<int, int>(UnavailableStock);
            var decks = new SaveData(SaveDataType.List);
            var inventory = root.GetData("inventory");
            var kept = new SaveData();
            bool hadCards = false;
            foreach (var entry in Items(inventory?.GetData("cardList")))
            {
                int slot;
                if (packages.IsGenerated(entry.GetData("id"), out slot))
                {
                    AddStock(counts, slot, entry.GetInt("num"));
                    hadCards = true;
                }
                else kept.AddToList(entry);
            }
            if (hadCards) Set(inventory, "cardList", kept);
            foreach (var deck in EnumerateDecks(root, packages))
            {
                var inserts = new SaveData(SaveDataType.List);
                var ordinary = new SaveData();
                int position = 0;
                foreach (var card in Items(deck.Cards))
                {
                    int slot;
                    if (packages.IsGenerated(card, out slot))
                    {
                        var entry = new SaveData();
                        entry.AddData("position", new SaveData(position));
                        entry.AddData("slot", new SaveData(slot));
                        inserts.AddToList(entry);
                    }
                    else ordinary.AddToList(card);
                    position++;
                }
                if (inserts.GetListCount() == 0) continue;
                Set(deck.Container, deck.Field, ordinary);
                var record = new SaveData();
                record.AddData("key", new SaveData(deck.Key));
                record.AddData("owned", new SaveData(deck.Owned ? 1 : 0));
                record.AddData("ordinary", new SaveData(Fingerprint(ordinary, packages)));
                record.AddData("inserts", inserts);
                decks.AddToList(record);
            }
            root.GetData("customStorage")?.GetDictionarySelf().Remove(LegacyRecipes);
            root.GetData("customStorage")?.GetDictionarySelf().Remove(OriginalRecipes);
            root.GetData("packageIdTable")?.GetDictionarySelf().Remove(PageProtection.AppendId);
            root.GetData("packageIdTable")?.GetDictionarySelf().Remove(PageProtection.LegacyAppendId);
            var pages = new SaveData();
            pages.AddData("inventory", EncodeStock(counts));
            pages.AddData("decks", decks);
            return pages;
        }

        // Call after recipe registration and before InventoryModel/BookModel deserialize their lists.
        internal static void Restore(SaveData root, SaveData pages)
        {
            Reset();
            if (pages == null) return;
            // The platform may serve the same in-memory snapshot more than once.
            Extract(root);
            var packages = new PackageIds(root);
            var locations = EnumerateDecks(root, packages).GroupBy(d => d.Key)
                .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
            var counts = new Dictionary<int, int>();
            foreach (var stack in Items(pages.GetData("inventory")))
                AddStock(counts, stack.GetInt("slot"), stack.GetInt("count"));
            foreach (var record in Items(pages.GetData("decks")))
            {
                DeckLocation deck;
                var edits = Items(record.GetData("inserts")).ToList();
                bool owned = record.GetInt("owned") != 0;
                if (!locations.TryGetValue(record.GetString("key"), out deck) ||
                    Fingerprint(deck.Cards, packages) != record.GetString("ordinary") ||
                    !ApplyInserts(deck, edits, packages, owned, counts))
                {
                    if (owned)
                        foreach (var edit in edits) AddStock(counts, edit.GetInt("slot"), 1);
                }
            }
            var inventory = EnsureNode(root, "inventory");
            var cards = EnsureNode(inventory, "cardList");
            foreach (var stack in counts.OrderBy(p => p.Key))
            {
                if (!Available(stack.Key))
                {
                    AddStock(UnavailableStock, stack.Key, stack.Value);
                    continue;
                }
                var row = new SaveData();
                row.AddData("id", packages.EncodeGenerated(stack.Key));
                row.AddData("num", new SaveData(stack.Value));
                cards.AddToList(row);
            }
        }

        private static bool ApplyInserts(DeckLocation deck, List<SaveData> edits, PackageIds packages,
            bool owned, Dictionary<int, int> counts)
        {
            var originals = Items(deck.Cards).ToList();
            int length = originals.Count + edits.Count;
            var byPosition = new Dictionary<int, int>();
            foreach (var edit in edits)
            {
                int position = edit.GetInt("position");
                if (position < 0 || position >= length || byPosition.ContainsKey(position)) return false;
                byPosition.Add(position, edit.GetInt("slot"));
            }
            if (deck.BookClass != null && deck.BookClass.IsWorkshop() &&
                Singleton<BookXmlList>.Instance.GetData(deck.BookClass).isError) return false;
            var result = new SaveData();
            int next = 0;
            for (int i = 0; i < length; i++)
            {
                int slot;
                if (!byPosition.TryGetValue(i, out slot)) result.AddToList(originals[next++]);
                else if (Available(slot)) result.AddToList(packages.EncodeGenerated(slot));
                else if (owned) AddStock(counts, slot, 1);
            }
            Set(deck.Container, deck.Field, result);
            return true;
        }

        private static bool Available(int slot)
        {
            var id = new LorId(PageProtection.AppendId, slot);
            var page = ItemXmlDataList.instance.GetCardItem(id, true);
            if (page == null || page.isError)
            {
                PageProtection.RememberBlank(id);
                return true;
            }
            // Never take over a different mod's real definition on a package collision.
            return PageProtection.IsBlank(page) || PageProtection.IsRegistered?.Invoke(page) == true;
        }

        private static void AddStock(Dictionary<int, int> counts, int slot, int count)
        {
            if (count < 0) throw new FormatException(Sidecar.Message("CoreInvalidStockCount"));
            int previous;
            counts.TryGetValue(slot, out previous);
            counts[slot] = checked(previous + count);
        }

        private static SaveData EncodeStock(Dictionary<int, int> counts)
        {
            var list = new SaveData(SaveDataType.List);
            foreach (var pair in counts.OrderBy(p => p.Key))
            {
                var row = new SaveData();
                row.AddData("slot", new SaveData(pair.Key));
                row.AddData("count", new SaveData(pair.Value));
                list.AddToList(row);
            }
            return list;
        }

        private static IEnumerable<SaveData> Items(SaveData node)
        {
            if (node != null) foreach (var item in node) yield return item;
        }

        private static void Set(SaveData parent, string key, SaveData value)
        {
            parent.GetDictionarySelf().Remove(key);
            parent.AddData(key, value);
        }

        private static SaveData EnsureNode(SaveData parent, string key)
        {
            var node = parent.GetData(key);
            if (node == null) parent.AddData(key, node = new SaveData());
            return node;
        }

        private sealed class DeckLocation
        {
            internal string Key, Field;
            internal SaveData Container;
            internal bool Owned;
            internal LorId BookClass;
            internal SaveData Cards { get { return Container.GetData(Field); } }
        }

        private static IEnumerable<DeckLocation> EnumerateDecks(SaveData root, PackageIds packages)
        {
            var books = root.GetData("bookInventory");
            foreach (var book in Items(books?.GetData("bookList")))
                foreach (var deck in BookDecks(book, "book", packages)) yield return deck;
            foreach (var deck in BookDecks(books?.GetData("blackSilence"), "blackSilence", packages))
                yield return deck;
            var floors = root.GetData("floorList");
            if (floors != null)
            {
                foreach (var floor in floors.GetDictionarySelf())
                {
                    int index = 0;
                    foreach (var unit in Items(floor.Value.GetData("unitList")))
                    {
                        string key = "floor/" + floor.Key + "/" + Invariant(index++);
                        foreach (var deck in BookDecks(unit.GetData("defaultBook"), key, packages)) yield return deck;
                    }
                }
            }
            int presetIndex = 0;
            foreach (var preset in Items(root.GetData("deckList")?.GetData("deckList")))
            {
                yield return new DeckLocation { Key = "preset/" + Invariant(presetIndex++) + "/" + preset.GetString("name"),
                    Field = "deck", Container = preset, Owned = false };
            }
        }

        private static IEnumerable<DeckLocation> BookDecks(SaveData book, string key, PackageIds packages)
        {
            if (book == null) yield break;
            var classId = packages.Decode(book.GetData("id"));
            key += "/" + Invariant(book.GetInt("instanceId")) + "/" + Key(classId);
            foreach (var field in DeckKeys)
                if (book.GetData(field) != null)
                    yield return new DeckLocation { Key = key + "/" + field, Field = field,
                        Container = book, Owned = true, BookClass = classId };
        }

        private static string Invariant(int value) { return value.ToString(CultureInfo.InvariantCulture); }

        // The length prefix keeps workshop package names unambiguous even when they contain punctuation.
        private static string Key(LorId id)
        {
            return Invariant(id.packageId.Length) + ":" + id.packageId + ":" + Invariant(id.id) + ";";
        }

        private static string Fingerprint(SaveData cards, PackageIds packages)
        {
            return string.Concat(Items(cards).Select(card => Key(packages.Decode(card))));
        }

        internal sealed class PackageIds
        {
            private readonly SaveData root;
            private readonly Dictionary<int, string> names = new Dictionary<int, string>();
            private int generatedPid;

            internal PackageIds(SaveData root)
            {
                this.root = root;
                var table = root.GetData("packageIdTable");
                if (table == null) return;
                foreach (var pair in table.GetDictionarySelf())
                {
                    int pid = pair.Value.GetIntSelf();
                    names[pid] = pair.Key;
                    if (pair.Key == PageProtection.AppendId) generatedPid = pid;
                }
            }

            internal bool IsGenerated(SaveData id, out int slot)
            {
                slot = 0;
                if (id == null || !names.TryGetValue(id.GetInt("pid"), out string name) ||
                    (name != PageProtection.AppendId && name != PageProtection.LegacyAppendId)) return false;
                slot = id.GetInt("_id");
                return true;
            }

            internal LorId Decode(SaveData id)
            {
                if (id == null) return LorId.None;
                if (id.GetDataType() == SaveDataType.Int) return new LorId(id.GetIntSelf());
                int pid = id.GetInt("pid");
                string name;
                if (!names.TryGetValue(pid, out name))
                {
                    var legacy = id.GetData("workshopId");
                    name = legacy == null ? "?" + Invariant(pid) :
                        legacy.GetUnsignedLongSelf().ToString(CultureInfo.InvariantCulture);
                }
                return new LorId(name, id.GetInt("_id"));
            }

            internal SaveData EncodeGenerated(int slot)
            {
                if (generatedPid == 0)
                {
                    // SaveManager initialized its reverse index before LibraryModel's load hook.
                    var reverse = ReversePackages(Singleton<SaveManager>.Instance);
                    generatedPid = 1;
                    while (names.ContainsKey(generatedPid) ||
                        (reverse.ContainsKey(generatedPid) && reverse[generatedPid] != PageProtection.AppendId)) generatedPid++;
                    EnsureNode(root, "packageIdTable").AddData(PageProtection.AppendId, new SaveData(generatedPid));
                    reverse[generatedPid] = PageProtection.AppendId;
                    names.Add(generatedPid, PageProtection.AppendId);
                }
                var id = new SaveData();
                id.AddData("_id", new SaveData(slot));
                id.AddData("pid", new SaveData(generatedPid));
                return id;
            }
        }
    }
}
