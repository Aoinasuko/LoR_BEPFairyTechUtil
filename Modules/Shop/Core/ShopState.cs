using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using DeviceOfHermes;
using GameSave;
using HarmonyLib;
using UnityEngine;

namespace BEPLibraryShop
{
    internal sealed class ShopState
    {
        internal int Points;
        internal Dictionary<LorId, int> Owned = new Dictionary<LorId, int>();
        internal Dictionary<BookModel, LorId> Slots = new Dictionary<BookModel, LorId>();
        internal HashSet<LorId> SoldBattlePages = new HashSet<LorId>();
        internal Dictionary<LorId, int> OfferPurchases = new Dictionary<LorId, int>();

        internal int Total(LorId id) => Owned.TryGetValue(id, out var count) ? count : 0;
        internal int Available(LorId id) => Total(id) - Slots.Values.Count(other => other == id);

        internal ShopState Copy() => new ShopState { Points = Points,
            Owned = new Dictionary<LorId, int>(Owned), Slots = new Dictionary<BookModel, LorId>(Slots),
            SoldBattlePages = new HashSet<LorId>(SoldBattlePages),
            OfferPurchases = new Dictionary<LorId, int>(OfferPurchases) };

        private static SaveData WriteId(LorId id)
        {
            var row = new SaveData();
            row.AddData("package", new SaveData(id.packageId));
            row.AddData("id", new SaveData(id.id));
            return row;
        }

        private static LorId ReadId(SaveData row)
        {
            if (row?.GetData("package")?.GetDataType() != SaveDataType.String ||
                row.GetData("id")?.GetDataType() != SaveDataType.Int || row.GetInt("id") < 0)
                throw new InvalidDataException("Invalid page id in shop data.");
            return new LorId(row.GetString("package"), row.GetInt("id"));
        }

        private static SaveData WriteCounts(Dictionary<LorId, int> counts)
        {
            var list = new SaveData(SaveDataType.List);
            foreach (var pair in counts)
            {
                if (pair.Value <= 0) throw new InvalidDataException("Invalid count in shop data.");
                var row = WriteId(pair.Key);
                row.AddData("count", new SaveData(pair.Value));
                list.AddToList(row);
            }
            return list;
        }

        private static int ReadCount(SaveData row)
        {
            if (row?.GetData("count")?.GetDataType() != SaveDataType.Int || row.GetInt("count") <= 0)
                throw new InvalidDataException("Invalid count in shop data.");
            return row.GetInt("count");
        }

        private static bool IsRetiredAccessory(LorId id) =>
            id.packageId == Entry.PackageId && id.id >= 1 && id.id <= 3;

        // A fusion parks its material outside the equip inventory, but that book still
        // owns its accessory. Page Inscription is optional, including on an older save.
        private static Func<BookModel[]> readReservedMaterials;
        private static BookModel[] ReservedMaterials()
        {
            if (readReservedMaterials == null)
            {
                // Ruina loads Workshop assemblies from their own folders with LoadFile.
                var mod = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BEPFTU.PageAppend");
                var api = mod?.GetType("BEPPageAppend.PageInscriptionApi");
                var method = api?.GetMethod("GetReservedKeyPageMaterials", Type.EmptyTypes);
                if (method?.ReturnType != typeof(BookModel[])) return Array.Empty<BookModel>();
                readReservedMaterials = (Func<BookModel[]>)method.CreateDelegate(typeof(Func<BookModel[]>));
            }
            return readReservedMaterials();
        }

        internal SaveData Encode()
        {
            var result = new SaveData();
            result.AddData("points", new SaveData(Points));
            result.AddData("owned", WriteCounts(Owned));
            result.AddData("offerPurchases", WriteCounts(OfferPurchases));
            var slots = new SaveData(SaveDataType.List);
            var reserved = Slots.Count == 0 ? null : new HashSet<BookModel>(ReservedMaterials());
            foreach (var pair in Slots)
            {
                string key = BookKey(pair.Key, checkInventory: !reserved.Contains(pair.Key));
                if (key == null) continue;
                var row = WriteId(pair.Value);
                row.AddData("book", new SaveData(key));
                slots.AddToList(row);
            }
            result.AddData("slots", slots);
            var sold = new SaveData(SaveDataType.List);
            foreach (var id in SoldBattlePages) sold.AddToList(WriteId(id));
            result.AddData("soldBattlePages", sold);
            return result;
        }

        internal static ShopState Decode(SaveData saved)
        {
            var state = new ShopState();
            if (saved == null) return state;
            if (saved.GetData("points")?.GetDataType() != SaveDataType.Int ||
                saved.GetData("owned")?.GetDataType() != SaveDataType.List ||
                saved.GetData("slots")?.GetDataType() != SaveDataType.List || saved.GetInt("points") < 0)
                throw new InvalidDataException("Invalid library shop data.");
            state.Points = saved.GetInt("points");
            var sold = saved.GetData("soldBattlePages");
            if (sold != null)
            {
                if (sold.GetDataType() != SaveDataType.List) throw new InvalidDataException("Invalid sales history.");
                foreach (SaveData row in sold) state.SoldBattlePages.Add(ReadId(row));
            }
            var purchases = saved.GetData("offerPurchases");
            if (purchases != null)
            {
                if (purchases.GetDataType() != SaveDataType.List) throw new InvalidDataException("Invalid purchase history.");
                var counts = new Dictionary<LorId, int>();
                foreach (SaveData row in purchases)
                {
                    var offerId = ReadId(row);
                    if (counts.ContainsKey(offerId)) throw new InvalidDataException("Duplicate offer in purchase history.");
                    counts.Add(offerId, ReadCount(row));
                }
                foreach (var offer in ShopCatalog.Products)
                    if (counts.TryGetValue(offer.OfferId, out int purchased) && offer.HasItemDefinition())
                        state.OfferPurchases.Add(offer.OfferId, purchased);
            }
            foreach (SaveData row in saved.GetData("owned"))
            {
                int count = ReadCount(row);
                var id = ReadId(row);
                if (!IsRetiredAccessory(id)) state.Owned.Add(id, count);
            }
            var slots = saved.GetData("slots");
            if (slots.GetListCount() == 0) return state;
            var books = new Dictionary<string, BookModel>(StringComparer.Ordinal);
            foreach (var book in AllBooks())
            {
                string key = BookKey(book, checkInventory: false);
                if (key != null) books[key] = book;
            }
            foreach (SaveData row in slots)
            {
                var id = ReadId(row);
                if (IsRetiredAccessory(id)) continue;
                var key = row.GetData("book")?.GetStringSelf();
                if (key == null) throw new InvalidDataException("Invalid equipment data.");
                // A page removed by another mod returns its accessory to loose stock.
                if (!books.TryGetValue(key, out var book)) continue;
                if (state.Available(id) <= 0) throw new InvalidDataException("More equipped accessories than owned.");
                state.Slots.Add(book, id);
            }
            return state;
        }

        private static readonly AccessTools.FieldRef<LibraryModel, List<LibraryFloorModel>> Floors =
            typeof(LibraryModel).FieldRefAccess<List<LibraryFloorModel>>("_floorList");
        private static readonly AccessTools.FieldRef<LibraryFloorModel, List<UnitDataModel>> AllUnits =
            typeof(LibraryFloorModel).FieldRefAccess<List<UnitDataModel>>("_unitDataList");

        private static IEnumerable<BookModel> AllBooks()
        {
            var inventory = Singleton<BookInventoryModel>.Instance;
            foreach (var book in inventory.GetBookList_equip()) yield return book;
            foreach (var book in ReservedMaterials()) yield return book;
            yield return inventory.GetBlackSilenceBook();
            foreach (var floor in Floors(LibraryModel.Instance))
                foreach (var unit in AllUnits(floor)) yield return unit.defaultBook;
        }

        internal static string BookKey(BookModel book, bool checkInventory = true)
        {
            if (!ShopCatalog.IsPresent(book?.ClassInfo)) return null;
            string identity;
            var owner = book.basicBookOwner;
            if (owner != null)
            {
                if (owner.OwnerSephirah == SephirahType.None || owner.defaultBook != book) return null;
                var floor = LibraryModel.Instance.GetFloor(owner.OwnerSephirah);
                int index = floor == null ? -1 : AllUnits(floor).IndexOf(owner);
                if (index < 0) return null;
                identity = string.Format(CultureInfo.InvariantCulture, "d/{0}/{1}", (int)owner.OwnerSephirah, index);
            }
            else
            {
                var inventory = Singleton<BookInventoryModel>.Instance;
                if (checkInventory && inventory.GetBlackSilenceBook() != book && inventory.GetBookByInstanceId(book.instanceId) != book)
                    return null;
                identity = "b/" + book.instanceId.ToString(CultureInfo.InvariantCulture);
            }
            return identity + "/" + book.BookId.id.ToString(CultureInfo.InvariantCulture) + "/" + book.BookId.packageId;
        }
    }

    internal static class ShopSave
    {
        private const string RevisionKey = "bep.libraryshop.revision.v1";
        private const string RetiredKey = "bep.libraryshop.state.v1";
        internal static ShopState Current = new ShopState();
        private static SaveData unavailableRevision;
        private static SaveData unavailableLegacy;
        internal static bool Readable => unavailableRevision == null && unavailableLegacy == null;
        private static int slot = 1;
        [ThreadStatic] private static int? readingSlot;
        [ThreadStatic] private static ShopState pendingWrite;
        [ThreadStatic] private static Action<bool> observeWrite;

        internal static void Persist(ShopState next)
        {
            if (!Readable) throw new InvalidOperationException("Shop save is unavailable.");
            bool? written = null;
            var previousPending = Mem.Replace(ref pendingWrite, next);
            var previousObserver = Mem.Replace(ref observeWrite, success => written = success);
            try
            {
                if (!Singleton<SaveManager>.Instance.SavePlayData(slot) || written == false)
                    throw new IOException("SavePlayData failed.");
                Current = next;
            }
            finally
            {
                pendingWrite = previousPending;
                observeWrite = previousObserver;
            }
        }

        [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.SavePlayData))]
        private static class LinkRevision
        {
            [HarmonyAfter(BEPFTU.Base.ModPaths.PackageId + ".pageappend")]
            private static void Prefix(int slot, SaveData savedata)
            {
                var state = pendingWrite ?? Current;
                var marker = unavailableRevision;
                if (Readable && (state.Points != 0 || state.Owned.Count != 0 || state.Slots.Count != 0 ||
                    state.SoldBattlePages.Count != 0 || state.OfferPurchases.Count != 0))
                    marker = new SaveData(ShopSidecar.Write(slot, state.Encode()));

                // Edit only this outgoing snapshot. CustomSaveStorageModel merges old keys across library loads.
                var storage = savedata.GetData("customStorage");
                if (storage == null)
                {
                    if (marker == null && unavailableLegacy == null) return;
                    storage = new SaveData();
                    savedata.AddData("customStorage", storage);
                }
                storage.GetDictionarySelf().Remove(RetiredKey);
                storage.GetDictionarySelf().Remove(RevisionKey);
                if (unavailableLegacy != null) storage.AddData(RetiredKey, unavailableLegacy);
                // AddData also sets the native type to Dictionary on a new library's untyped storage.
                if (marker != null) storage.AddData(RevisionKey, marker);
            }
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
        private static class ResetLibrary
        {
            private static void Prefix()
            {
                ShopEconomy.ResetSession();
                Current = new ShopState();
                unavailableRevision = null;
                unavailableLegacy = null;
                slot = readingSlot ?? 1;
            }
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.LoadFromSaveData))]
        private static class LoadLibrary
        {
            private static void Prefix() => ShopEconomy.ResetSession();

            private static void Postfix(SaveData data)
            {
                var storage = data.GetData("customStorage");
                var marker = storage?.GetData(RevisionKey);
                Current = new ShopState();
                unavailableRevision = marker;
                unavailableLegacy = storage?.GetData(RetiredKey);
                if (marker == null && unavailableLegacy == null) return;
                try
                {
                    if (marker == null)
                        Current = ShopState.Decode(unavailableLegacy);
                    else
                    {
                        if (marker.GetDataType() != SaveDataType.String)
                            throw new InvalidDataException("Invalid shop revision marker.");
                        Current = ShopState.Decode(ShopSidecar.Read(marker.GetStringSelf()));
                    }
                    unavailableRevision = null;
                    unavailableLegacy = null;
                }
                catch (Exception e)
                {
                    Debug.LogError("[B.E.P LibraryShop] Could not load the linked shop save: " + e);
                }
            }
        }

        [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.LoadPlayData))]
        private static class TrackSlot
        {
            private static void Prefix(int slot, ref Action<SaveData> callback)
            {
                var original = callback;
                callback = data =>
                {
                    var previous = readingSlot;
                    readingSlot = slot;
                    try { original(data); }
                    finally { readingSlot = previous; }
                };
            }
        }

        [HarmonyPatch]
        private static class CheckFileWrite
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(PlatformCore_steam), nameof(PlatformCore_steam.SavePlayData));
                yield return AccessTools.DeclaredMethod(typeof(PlatformCore_default), nameof(PlatformCore_default.SavePlayData));
            }

            private static void Prefix(ref Action<bool> callback)
            {
                var observer = observeWrite;
                if (observer == null) return;
                var original = callback;
                callback = success => { observer(success); original(success); };
            }
        }

        [HarmonyPatch(typeof(BookInventoryModel), nameof(BookInventoryModel.RemoveBook))]
        private static class RemoveSlot
        {
            private static void Postfix(BookModel book, bool __result)
            { if (__result) ShopEconomy.ReleaseBook(book); }
        }

        [HarmonyPatch(typeof(BookInventoryModel), nameof(BookInventoryModel.RemoveBookByFeed))]
        private static class FeedSlot
        {
            private static void Postfix(BookModel book)
            { if (book != null && !book.IsBasicBook()) ShopEconomy.ReleaseBook(book); }
        }
    }
}
