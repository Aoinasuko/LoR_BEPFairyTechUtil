using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using BEPFTU.Base;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPFTU.RuinaDuelPatch
{
    // A slot is local to a save. Both machines build detached copies, with identical
    // IDs for one player's cards even if the other player has the same slot numbers.
    internal static partial class GeneratedPages
    {
        private const string Exploration = "bep.fairytechutil.pageexplorationbattle";
        private const string Recipe = "bep.pageappend";
        private const string Temporary = Recipe + ".temporary";
        private const string Lore = "@" + Recipe + ".lore.";
        private const string Face = "@" + Recipe + ".face/";
        private const int MaxDefinitions = 512;
        private const int MaxDepth = 64;
        private static readonly Dictionary<LorId, DiceCardXmlInfo> Cards = new Dictionary<LorId, DiceCardXmlInfo>();
        private static readonly Dictionary<LorId, BookXmlInfo> Books = new Dictionary<LorId, BookXmlInfo>();
        private static readonly Dictionary<LorId, int> Sizes = new Dictionary<LorId, int>();
        private static MethodInfo intern, decodeCard;
        private delegate bool LookupFace(LorId id, out DiceCardXmlInfo card);
        private static LookupFace lookupFace;

        internal static bool TryCard(LorId id, out DiceCardXmlInfo card) =>
            Cards.TryGetValue(id, out card) || (lookupFace != null &&
            id.packageId?.StartsWith(Face, StringComparison.Ordinal) == true && lookupFace(id, out card));

        internal static bool IsDynamic(string package) => package == Exploration || package == Recipe ||
            package == Temporary || package?.StartsWith(Lore, StringComparison.Ordinal) == true ||
            package?.StartsWith(Face, StringComparison.Ordinal) == true;

        internal static void Bind()
        {
            intern = AccessTools.Method(Bridge.Type("RuinaDuel.Battle.Composition").GetNestedType(
                "PackageIdTables", BindingFlags.NonPublic), "Intern") ?? throw new MissingMethodException("PackageIdTables.Intern");
            decodeCard = Bridge.Method("RuinaDuel.Battle.MasterDefinitions", "DecodeCard");
            const string adapter = "BEPKeywordSet.PageInscription_Adapter";
            if (Bridge.Type(adapter) != null)
                lookupFace = Bridge.Bind<LookupFace>(adapter, "TryGetFace");
        }

        internal static void Install(Harmony harmony)
        {
            Bind();
            if (Bridge.Type(Explore + "CampaignCatalog") == null) return;
            // HarmonyX runs every prefix even when the original is skipped.
            // Util's campaign lookup writes null on a miss, so the duel catalog
            // must resolve the alias after that lookup, never before it.
            var signature = new[] { typeof(LorId), typeof(bool) };
            harmony.Patch(AccessTools.Method(typeof(ItemXmlDataList), "GetCardItem", signature),
                prefix: new HarmonyMethod(typeof(GeneratedPages), nameof(CardLookup)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(BookXmlList), "GetData", signature),
                prefix: new HarmonyMethod(typeof(GeneratedPages), nameof(BookLookup)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(CustomizingCardArtworkLoader), "GetSpecificArtworkSprite"),
                postfix: new HarmonyMethod(typeof(GeneratedPages), nameof(ExplorationArtwork)));
        }

        // BattleDiceCardUI only queries Workshop artwork for mod IDs. Exploration
        // rolls use the base game's art even though their package ID is virtual.
        private static void ExplorationArtwork(string id, string name, ref UnityEngine.Sprite __result)
        {
            if (id != Exploration || catalog == null || __result != null || string.IsNullOrEmpty(name)) return;
            foreach (char ch in name)
                if (ch != '_' && !char.IsLetterOrDigit(ch)) return;
            __result = Singleton<AssetBundleManagerRemake>.Instance.LoadCardSprite(name);
        }

        private static bool CardLookup(LorId __0, ref DiceCardXmlInfo __result)
        {
            if (__0?.packageId != Exploration || !Cards.TryGetValue(__0, out var page)) return true;
            __result = page;
            return false;
        }

        private static bool BookLookup(LorId __0, ref BookXmlInfo __result)
        {
            if (__0?.packageId != Exploration || !Books.TryGetValue(__0, out var book)) return true;
            __result = book;
            return false;
        }

        private static string Key(char kind, int slot) => kind + slot.ToString(CultureInfo.InvariantCulture);

        private static void WriteId(SaveData data, string key, LorId id)
        {
            data.AddData(key + "Pid", new SaveData(id.packageId ?? ""));
            data.AddData(key + "Id", new SaveData(id.id));
        }

        private static LorId ReadId(SaveData data, string key)
        {
            if (data.GetData(key + "Pid")?.GetDataType() != SaveDataType.String ||
                data.GetData(key + "Id")?.GetDataType() != SaveDataType.Int)
                throw new InvalidDataException("Missing page ID: " + key);
            return new LorId(data.GetString(key + "Pid"), data.GetInt(key + "Id"));
        }

        internal static void Export(BookModel book, SaveData unit)
        {
            var writer = new Writer();
            writer.TrackBook(book.BookId);
            foreach (var page in book.GetCardListFromAllDeck())
                if (page != null) writer.TrackCard(page.id);
            writer.WriteEquipment(book);
            if (writer.Data.GetDictionarySelf().Count != 0)
                unit.AddData("generated", writer.Data);
        }

        private sealed partial class Writer
        {
            internal readonly SaveData Data = new SaveData();
            private readonly HashSet<int> path = new HashSet<int>();
            private Dictionary<int, SaveData> recipes;
            private readonly SparringPages pages = SparringPages.Current;

            internal void TrackBook(LorId id)
            {
                if (id.packageId == Exploration) TrackRoll('B', id.id);
            }

            internal void TrackCard(LorId id)
            {
                if (id.packageId == Exploration) TrackRoll('C', id.id);
                if (id.packageId != Recipe) return;
                string key = Key('R', id.id);
                if (Data.GetData(key) != null) return;
                if (pages == null || !path.Add(id.id) || path.Count > MaxDepth ||
                    Data.GetDictionarySelf().Count + path.Count > MaxDefinitions)
                    throw new InvalidDataException("Unavailable or recursive inscription: " + id);
                if (recipes == null)
                {
                    recipes = new Dictionary<int, SaveData>();
                    foreach (var row in pages.ExportRecipes())
                        if (row.GetData("slot") != null) recipes.Add(row.GetInt("slot"), row);
                }
                if (!recipes.TryGetValue(id.id, out var recipe))
                    throw new InvalidDataException("Missing inscription: " + id);
                TrackCard(ReadId(recipe, "base"));
                TrackCard(ReadId(recipe, "material"));
                Data.AddData(key, recipe);
                path.Remove(id.id);
            }
        }

        internal static void Import(SaveData unit, bool host)
        {
            var data = unit.GetData("generated");
            if (data == null) return;
            if (data.GetDataType() != SaveDataType.Dictionary || data.GetDictionarySelf().Count > MaxDefinitions + 2)
                throw new InvalidDataException("Invalid generated page list.");
            var reader = new Reader(data, host);
            var book = unit.GetData("book") ?? throw new InvalidDataException("Missing key page.");
            var id = LorId.LoadFromSaveData(book.GetData("id"));
            if (id.packageId == Exploration)
            {
                book.GetDictionarySelf()["id"] = SaveId(reader.BookId(id));
                unit.GetDictionarySelf()["coreDef"] = new SaveData("");
                unit.GetDictionarySelf()["coreSig"] = new SaveData("");
            }
            foreach (string name in new[] { "deck", "deck2", "deck3", "deck4" })
            {
                var deck = book.GetData(name);
                if (deck == null) continue;
                var mapped = new SaveData(SaveDataType.List);
                foreach (var slot in deck)
                {
                    var card = LorId.LoadFromSaveData(slot);
                    mapped.AddToList(card.packageId == Recipe || card.packageId == Exploration
                        ? SaveId(reader.Card(card).id) : slot);
                }
                book.GetDictionarySelf()[name] = mapped;
            }
            var definitions = unit.GetData("cardDefs");
            if (definitions != null)
            {
                var ordinary = new SaveData(SaveDataType.List);
                foreach (var entry in definitions)
                {
                    var xml = (DiceCardXmlInfo)decodeCard.Invoke(null, new object[] { entry.GetString("blob") });
                    if (xml?.workshopID != Recipe && xml?.workshopID != Exploration) ordinary.AddToList(entry);
                }
                unit.GetDictionarySelf()["cardDefs"] = ordinary;
            }
            reader.MapLore(book, unit.GetData("passiveSlots"));
            // This flag never crosses the wire. Rebuild receives the same denormalized
            // snapshot after RuinaDuel has finished restoring the native passive slots.
            data.GetDictionarySelf()["host"] = new SaveData(host ? 1 : 0);
        }

        private static SaveData SaveId(LorId id)
        {
            // GetSaveData alone updates only the forward table. The inverse table is
            // needed immediately by LoadFromSaveData, including on a first encounter.
            intern.Invoke(null, new object[] { id.packageId });
            return id.GetSaveData();
        }

        internal static void Rebuild(BookModel book, SaveData unit)
        {
            var data = unit.GetData("generated");
            if (data != null) new Reader(data, data.GetInt("host") != 0).ReadEquipment(book);
        }

        private sealed partial class Reader
        {
            private readonly SaveData data;
            private readonly int offset;
            private readonly HashSet<int> path = new HashSet<int>();

            internal Reader(SaveData data, bool host)
            {
                this.data = data;
                offset = host ? 1000000000 : 1500000000;
            }

            private int Alias(int slot)
            {
                if (slot <= 0 || slot >= 500000000) throw new InvalidDataException("Invalid generated page slot.");
                return offset + slot;
            }

            internal DiceCardXmlInfo Card(LorId id)
            {
                if (id.packageId == Temporary) throw new InvalidDataException("Unexpected battle-only page.");
                if (id.packageId != Recipe && id.packageId != Exploration)
                {
                    var page = ItemXmlDataList.instance.GetCardItem(id, true);
                    if (page == null || page.isError || page.id != id)
                        throw new InvalidDataException("Missing inscription source: " + id);
                    return page;
                }
                var alias = new LorId(id.packageId == Recipe ? Temporary : Exploration, Alias(id.id));
                if (Cards.TryGetValue(alias, out var known)) return known;
                var result = id.packageId == Recipe ? Compose(id.id, alias) : ReadCard(id.id, alias);
                if (result.id != alias) throw new InvalidDataException("Generated page ID mismatch.");
                Cards.Add(alias, result);
                return result;
            }

            private DiceCardXmlInfo Compose(int slot, LorId alias)
            {
                var row = data.GetData(Key('R', slot));
                if (row == null || row.GetInt("slot") != slot || !path.Add(slot) || path.Count > MaxDepth)
                    throw new InvalidDataException("Invalid inscription reference: " + slot);
                var basis = Card(ReadId(row, "base"));
                var material = Card(ReadId(row, "material"));
                path.Remove(slot);
                int count = Size(basis.id) + Size(material.id);
                if (count > MaxDefinitions) throw new InvalidDataException("Too many inscription ingredients.");
                int mode = row.GetInt("mode"), a = row.GetInt("baseDie"), b = row.GetInt("materialDie");
                if (mode < 0 || mode > 2 || (mode == 0 ? a != -1 || b != -1 :
                    a < 0 || b < 0 || a >= basis.DiceBehaviourList.Count || b >= material.DiceBehaviourList.Count) ||
                    mode == 2 && string.IsNullOrEmpty(material.DiceBehaviourList[b].Script))
                    throw new InvalidDataException("Invalid inscription dice: " + slot);
                var pages = SparringPages.Current ?? throw new InvalidDataException("PageAppend unavailable.");
                bool? forbidden = row.GetData("forbidden") == null ? (bool?)null : row.GetInt("forbidden") != 0;
                var page = pages.Compose(Entry.Id, basis, material, a, b, mode == 2, forbidden,
                    row.GetData("name")?.GetStringSelf(), alias.id, slot);
                Sizes.Add(alias, count);
                return page;
            }

            private static int Size(LorId id) => Sizes.TryGetValue(id, out int count) ? count : 1;
        }

        internal static void Clear()
        {
            try
            {
                SparringPages.Current?.ClearTemporary(Entry.Id);
            }
            finally
            {
                Cards.Clear();
                Books.Clear();
                Sizes.Clear();
                if (catalog != null)
                {
                    Bridge.Method(Explore + "ExplorationCardCatalog", "Clear").Invoke(catalog, null);
                    catalog = null;
                }
            }
        }
    }
}
