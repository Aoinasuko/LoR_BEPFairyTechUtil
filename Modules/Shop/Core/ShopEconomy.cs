using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using BEPFTU.Base;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPLibraryShop
{
    internal sealed class BulkSaleQuote
    {
        internal readonly int TotalCount, TotalPP, StartingBalance;
        internal readonly ReadOnlyDictionary<(ShopKind Kind, LorId Id), (int Count, int Price)> Lines;
        private readonly Func<ShopItem, bool> matches;

        internal BulkSaleQuote(Dictionary<(ShopKind, LorId), (int, int)> lines, int count, int points,
            int balance, Func<ShopItem, bool> matches)
        {
            Lines = new ReadOnlyDictionary<(ShopKind, LorId), (int, int)>(lines);
            TotalCount = count;
            TotalPP = points;
            StartingBalance = balance;
            this.matches = matches;
        }

        internal bool MatchesInventory(IEnumerable<ShopItem> inventory)
        {
            var remaining = new HashSet<(ShopKind, LorId)>(Lines.Keys);
            foreach (var sale in inventory)
            {
                if (matches != null && !matches(sale)) continue;
                var key = (sale.Kind, sale.Id);
                if (!remaining.Remove(key)) return false;
                var line = Lines[key];
                if (line.Count != sale.Count || line.Price != sale.Price) return false;
            }
            return remaining.Count == 0;
        }
    }

    internal static class ShopEconomy
    {
        private static readonly AccessTools.FieldRef<InventoryModel, List<DiceCardItemModel>> Cards =
            typeof(InventoryModel).FieldRefAccess<List<DiceCardItemModel>>("_cardList");
        private static readonly AccessTools.FieldRef<CustomCoreBookInventoryModel, List<int>> Skins =
            typeof(CustomCoreBookInventoryModel).FieldRefAccess<List<int>>("CustomCoreBookIdListV2");
        private static readonly AccessTools.FieldRef<BookInventoryModel, int> NextBook =
            typeof(BookInventoryModel).FieldRefAccess<int>("_nextInstanceId");
        private static bool busy;
        private static int lastToken;
        private static TradeSession session;
        private static InventoryModel Inventory => Singleton<InventoryModel>.Instance;
        private static BookInventoryModel Books => Singleton<BookInventoryModel>.Instance;
        // Read the rows that Ruina actually saves. Other mods may expose virtual copies
        // through the public inventory listing.
        private static List<DiceCardItemModel> Stock => Cards(Inventory);
        private static TradeSession OpenTrade => session != null && !session.Detached ? session : null;
        internal static ShopState VisibleState => OpenTrade?.State ?? ShopSave.Current;
        internal static int Balance => VisibleState.Points;
        internal static int Available(LorId id) => VisibleState.Available(id);
        internal static AccessoryDef Equipped(BookModel book) => book != null &&
            (SparringAccessories.TryGet(book, out var id) || ShopSave.Current.Slots.TryGetValue(book, out id))
                ? ShopCatalog.FindAccessory(id) : null;

        // Native autosaves (including saves by other mods) must see a matching native
        // inventory and PP snapshot. Keep the cart separate until the closing save.
        private sealed class TradeSession
        {
            internal int Token;
            internal bool Dirty, Detached;
            internal BulkSaleQuote Quote;
            internal readonly ShopState State;
            internal readonly Dictionary<LorId, int> CardChanges, BookPurchases;
            internal readonly HashSet<LorId> Symbols;

            internal TradeSession(TradeSession source = null)
            {
                State = (source?.State ?? ShopSave.Current).Copy();
                Token = source?.Token ?? 0;
                Dirty = source != null && source.Dirty;
                CardChanges = source == null ? new Dictionary<LorId, int>() : new Dictionary<LorId, int>(source.CardChanges);
                BookPurchases = source == null ? new Dictionary<LorId, int>() : new Dictionary<LorId, int>(source.BookPurchases);
                Symbols = source == null ? new HashSet<LorId>() : new HashSet<LorId>(source.Symbols);
            }

            internal void Add(ShopKind kind, LorId id, int unitPrice, int amount)
            {
                // A positive amount buys copies, a negative amount sells them.
                int points = checked((int)((long)State.Points - (long)unitPrice * amount));
                switch (kind)
                {
                    case ShopKind.Accessory:
                        int owned = checked(State.Total(id) + amount);
                        if (owned == 0) State.Owned.Remove(id);
                        else State.Owned[id] = owned;
                        break;
                    case ShopKind.BattlePage:
                        AddChange(CardChanges, id, amount);
                        if (amount < 0) State.SoldBattlePages.Add(id);
                        break;
                    case ShopKind.KeyPage:
                        AddChange(BookPurchases, id, amount);
                        break;
                    case ShopKind.BattleSymbol:
                        if (amount != 1 || !Symbols.Add(id))
                            throw new InvalidOperationException("Invalid battle symbol purchase.");
                        break;
                }
                State.Points = points;
                Quote = null;
                Dirty = true;
            }

            private static void AddChange(Dictionary<LorId, int> changes, LorId id, int amount)
            {
                changes.TryGetValue(id, out int previous);
                int value = checked(previous + amount);
                if (value == 0) changes.Remove(id);
                else changes[id] = value;
            }
        }

        internal static int OpenSession()
        {
            if (OpenTrade != null) return session.Token;
            if (session == null) session = new TradeSession();
            session.Detached = false;
            lastToken = lastToken == int.MaxValue ? 1 : lastToken + 1;
            session.Token = lastToken;
            return session.Token;
        }

        internal static bool CloseSession(int token, out string message, bool forced = false)
        {
            message = null;
            var trade = OpenTrade;
            if (trade == null || trade.Token != token) return true;
            if (busy) { message = InvalidItem; return false; }
            trade.Quote = null;
            if (trade.Dirty && !SaveTrades(trade, out message))
            {
                // The window can be destroyed by a native phase change. Retain failed
                // work for the next visit to this library, without exposing it to saves.
                if (forced) trade.Detached = true;
                return false;
            }
            session = null;
            return true;
        }

        internal static void ResetSession() => session = null;

        internal static void ReleaseBook(BookModel book)
        {
            ShopSave.Current.Slots.Remove(book);
            session?.State.Slots.Remove(book);
        }

        // WinStage runs before the game's result save. Keep a detached cart (failed
        // checkout) in sync so a later retry cannot overwrite the reward.
        internal static int CreditReception(long amount)
        {
            if (amount <= 0 || !ShopSave.Readable) return 0;
            var current = ShopSave.Current;
            int largest = Math.Max(current.Points, session?.State.Points ?? 0);
            int credited = (int)Math.Min(amount, int.MaxValue - largest);
            current.Points += credited;
            if (session != null)
            {
                session.State.Points += credited;
                session.Quote = null;
            }
            return credited;
        }

        internal static void DepositExplorationPoints(int amount)
        {
            if (session != null || busy || amount <= 0)
                throw new InvalidOperationException("Invalid exploration settlement.");
            var next = ShopSave.Current.Copy();
            next.Points = checked(next.Points + amount);
            ShopSave.Persist(next);
        }

        private static bool Tradable(DiceCardXmlInfo card) => ShopCatalog.IsPresent(card) && card.optionList != null &&
            !card.optionList.Contains(CardOption.Basic) && !card.optionList.Contains(CardOption.NoInventory);
        private static bool Tradable(BookXmlInfo book) => ShopCatalog.IsPresent(book) && !book.canNotEquip &&
            !book.optionList.Contains(BookOption.Basic) && book.id != 102;
        private static DiceCardItemModel PhysicalCard(LorId id) => Stock.Find(row => row?.ClassInfo?.id == id);
        private static int ProjectedCount(int nativeCount, Dictionary<LorId, int> changes, LorId id)
        {
            if (changes == null || !changes.TryGetValue(id, out int pending)) return nativeCount;
            return (int)Math.Max(0L, Math.Min(int.MaxValue, (long)nativeCount + pending));
        }

        internal static IEnumerable<ShopItem> ForSale(bool symbols)
        {
            foreach (var offer in ShopCatalog.Products)
            {
                if ((offer.Kind == ShopKind.BattleSymbol) != symbols) continue;
                var item = Resolve(offer);
                if (item != null) yield return item;
            }
        }

        private static ShopItem Resolve(Product offer)
        {
            if (!offer.MeetsStoryRequirements) return null;
            var item = new ShopItem { Id = offer.Id, Kind = offer.Kind, Price = offer.Price, Offer = offer };
            switch (offer.Kind)
            {
                case ShopKind.BattlePage:
                    item.Card = ItemXmlDataList.instance.GetCardItem(offer.Id, true);
                    if (!Tradable(item.Card)) return null;
                    item.Count = ProjectedCount(PhysicalCard(offer.Id)?.num ?? 0, OpenTrade?.CardChanges, offer.Id);
                    break;
                case ShopKind.KeyPage:
                    item.Book = Singleton<BookXmlList>.Instance.GetData(offer.Id);
                    if (!Tradable(item.Book)) return null;
                    item.Count = ProjectedCount(Books.GetBookCount(offer.Id), OpenTrade?.BookPurchases, offer.Id);
                    break;
                case ShopKind.BattleSymbol:
                    // Resolve at display time because the optional symbol module can load after Shop.
                    item.Symbol = BattleSymbolServices.Resolve?.Invoke(offer.Id);
                    if (item.Symbol == null) return null;
                    item.Count = OpenTrade?.Symbols.Contains(offer.Id) == true ||
                        BattleSymbolServices.IsUnlocked?.Invoke(offer.Id) == true ? 1 : 0;
                    break;
                default:
                    item.Accessory = ShopCatalog.FindAccessory(offer.Id);
                    if (item.Accessory == null) return null;
                    item.Count = VisibleState.Total(offer.Id);
                    break;
            }
            return item;
        }

        private static ShopItem SaleCard(DiceCardXmlInfo card, DiceCardItemModel row = null)
        {
            if (!Tradable(card)) return null;
            int count = ProjectedCount(row?.num ?? 0, OpenTrade?.CardChanges, card.id);
            return count <= 0 ? null : new ShopItem { Kind = ShopKind.BattlePage, Id = card.id,
                Card = card, Count = count, Price = ExplorationServices.PageSalePrice(card.Chapter, row?.GetRarity() ?? card.Rarity) };
        }

        private static ShopItem SaleAccessory(AccessoryDef accessory, int count)
        {
            return accessory == null || count <= 0 ? null : new ShopItem { Kind = ShopKind.Accessory, Id = accessory.Id,
                Accessory = accessory, Count = count, Price = ExplorationServices.PageSalePrice(accessory.Chapter, accessory.Rarity) };
        }

        internal static IEnumerable<ShopItem> Sellable()
        {
            var pending = OpenTrade;
            // A purchase is visible before it gets a native inventory row. Match
            // those IDs while visiting the native rows, once even for a large cart.
            var incoming = pending != null && pending.CardChanges.Count != 0
                ? new HashSet<LorId>(pending.CardChanges.Where(pair => pair.Value > 0).Select(pair => pair.Key)) : null;
            foreach (var row in Stock)
            {
                if (row?.ClassInfo == null) continue;
                incoming?.Remove(row.GetID());
                var sale = SaleCard(row.ClassInfo, row);
                if (sale != null) yield return sale;
            }
            if (incoming != null)
                foreach (var id in incoming)
                {
                    var sale = SaleCard(ItemXmlDataList.instance.GetCardItem(id, true));
                    if (sale != null) yield return sale;
                }
            var state = VisibleState;
            if (state.Owned.Count == 0) yield break;
            var equipped = state.Slots.Values.GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());
            foreach (var accessory in ShopCatalog.Accessories)
            {
                if (!state.Owned.TryGetValue(accessory.Id, out int owned)) continue;
                equipped.TryGetValue(accessory.Id, out int used);
                var sale = SaleAccessory(accessory, owned - used);
                if (sale != null) yield return sale;
            }
        }

        private static ShopItem CurrentSale(ShopItem item)
        {
            if (item?.Id == null || item.Offer != null) return null;
            if (item.Kind == ShopKind.Accessory) return SaleAccessory(ShopCatalog.FindAccessory(item.Id), Available(item.Id));
            if (item.Kind != ShopKind.BattlePage) return null;
            var row = PhysicalCard(item.Id);
            return SaleCard(row?.ClassInfo ?? ItemXmlDataList.instance.GetCardItem(item.Id, true), row);
        }

        private static int MaxSale(ShopItem current) =>
            current == null ? 0 : Math.Min(current.Count, (int.MaxValue - Balance) / current.Price);

        internal static int SellLimit(ShopItem item) => ShopSave.Readable ? MaxSale(CurrentSale(item)) : 0;

        private static string RequiredPageName(LorId id)
        {
            string name = ItemXmlDataList.instance.GetCardItem(id, true)?.Name;
            if (!string.IsNullOrWhiteSpace(name)) return name;
            return string.IsNullOrEmpty(id.packageId) ? id.id.ToString() : id.packageId + ":" + id.id;
        }

        internal static string BuyError(ShopItem row, out ShopItem current)
        {
            current = null;
            if (!ShopSave.Readable) return ShopText.Get("SaveUnavailable");
            if (row?.Offer == null || !ShopCatalog.Products.Contains(row.Offer)) return InvalidItem;
            current = Resolve(row.Offer);
            if (current == null) return InvalidItem;
            if (current.Kind == ShopKind.BattleSymbol)
            {
                if (current.Count > 0) return ShopText.Get("SymbolUnlocked");
                if (BattleSymbolServices.CanUnlock?.Invoke() != true ||
                    BattleSymbolServices.IsUnlocked == null || BattleSymbolServices.Unlock == null)
                    return ShopText.Get("SymbolUnavailable");
            }
            if (current.IsSaleLocked)
            {
                var missing = current.Offer.RequiredSales.Where(id => !VisibleState.SoldBattlePages.Contains(id));
                return ShopText.Get("RequiredPageSales", string.Join(" / ", missing.Select(RequiredPageName)));
            }
            if (current.Offer.RemainingPurchases == 0) return ShopText.Get("SoldOut");
            if (current.Count < 0 || current.Count == int.MaxValue) return InvalidItem;
            if (current.Kind == ShopKind.BattlePage && CombatPageCapacity.Remaining(current.Id, current.Count) == 0)
                return ShopText.Get("CombatPageLimit", CombatPageCapacity.DefaultLimit);
            if (current.Kind == ShopKind.KeyPage && current.Count >= current.Book.Limit)
                return ShopText.Get("KeyPageLimit");
            if (Balance < current.Price) return ShopText.Get("InsufficientPoints");
            return null;
        }

        internal static bool TryBuy(ShopItem item, out string message)
        {
            message = BuyError(item, out var current);
            return message == null && Submit(current, 1, out message);
        }

        internal static bool TrySell(ShopItem item, int amount, out string message)
        {
            if (!ShopSave.Readable) { message = ShopText.Get("SaveUnavailable"); return false; }
            var current = CurrentSale(item);
            if (current == null || current.Price != item.Price || amount <= 0 || amount > MaxSale(current))
            {
                message = InvalidItem;
                return false;
            }
            return Submit(current, -amount, out message);
        }

        internal static bool TryQuoteBulkSale(IEnumerable<ShopItem> displayed, Func<ShopItem, bool> matches,
            out BulkSaleQuote quote, out string message)
        {
            quote = null;
            message = ShopText.Get("BulkSaleChanged");
            var trade = OpenTrade;
            if (trade == null || busy) return false;
            trade.Quote = null;
            if (!ShopSave.Readable) { message = ShopText.Get("SaveUnavailable"); return false; }
            if (displayed == null) return false;
            busy = true;
            try
            {
                var lines = new Dictionary<(ShopKind, LorId), (int, int)>();
                long count = 0, points = 0;
                foreach (var item in displayed)
                {
                    if (item?.Id == null || item.Offer != null || item.Count <= 0 || item.Price <= 0 ||
                        (item.Kind != ShopKind.BattlePage && item.Kind != ShopKind.Accessory)) return false;
                    var key = (item.Kind, item.Id);
                    if (lines.ContainsKey(key)) return false;
                    lines.Add(key, (item.Count, item.Price));
                    count += item.Count;
                    points += (long)item.Count * item.Price;
                    if (points > int.MaxValue - Balance) { message = ShopText.Get("BulkSalePPOverflow"); return false; }
                }
                if (lines.Count == 0) { message = ShopText.Get("NoPagesToSell"); return false; }
                var draft = new BulkSaleQuote(lines, (int)count, (int)points, Balance, matches);
                if (!draft.MatchesInventory(Sellable()) || OpenTrade != trade) return false;
                trade.Quote = quote = draft;
                message = null;
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[B.E.P LibraryShop] Could not quote bulk sale: " + e); return false; }
            finally { busy = false; }
        }

        internal static void CancelBulkSale(BulkSaleQuote quote)
        {
            if (session != null && ReferenceEquals(session.Quote, quote)) session.Quote = null;
        }

        internal static bool TryConfirmBulkSale(BulkSaleQuote quote, out string message)
        {
            message = ShopText.Get("BulkSaleChanged");
            var trade = OpenTrade;
            if (busy || quote == null || trade == null || !ReferenceEquals(trade.Quote, quote)) return false;
            trade.Quote = null;
            if (!ShopSave.Readable) { message = ShopText.Get("SaveUnavailable"); return false; }
            busy = true;
            try
            {
                if (quote.TotalPP > int.MaxValue - Balance) { message = ShopText.Get("BulkSalePPOverflow"); return false; }
                if (Balance != quote.StartingBalance || !quote.MatchesInventory(Sellable()) || OpenTrade != trade) return false;
                // Populate a copy so a failed validation or quantity update never
                // leaves an earlier line sold. The closing save commits the cart.
                var updated = new TradeSession(trade);
                foreach (var pair in quote.Lines)
                    updated.Add(pair.Key.Kind, pair.Key.Id, pair.Value.Price, -pair.Value.Count);
                session = updated;
                message = null;
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[B.E.P LibraryShop] Could not confirm bulk sale: " + e); return false; }
            finally { busy = false; }
        }

        private static bool Submit(ShopItem item, int signedAmount, out string message)
        {
            message = InvalidItem;
            if (busy || (session != null && session.Detached)) return false;
            var trade = OpenTrade ?? new TradeSession();
            trade.Add(item.Kind, item.Id, item.Price, signedAmount);
            if (signedAmount > 0 && item.Offer.PurchaseLimit.HasValue)
            {
                var purchases = trade.State.OfferPurchases;
                purchases.TryGetValue(item.Offer.OfferId, out int purchased);
                purchases[item.Offer.OfferId] = checked(purchased + signedAmount);
            }
            message = null;
            return OpenTrade != null || SaveTrades(trade, out message);
        }

        internal static bool CanEditBook(BookModel book)
        {
            if (SparringAccessories.IsCopy(book) || SparringAccessories.IsPreparing) return false;
            if (ShopState.BookKey(book) == null) return false;
            // Roland's special inventory page is Basic, but its basicBookOwner is
            // null. Native IsLockByBluePrimary assumes a default page for every Basic.
            var librarian = book.owner ?? book.basicBookOwner;
            return librarian == null || (!librarian.forceItemChangeLock &&
                !LibraryModel.Instance.IsClearTheBlueReverberationPrimary(librarian.OwnerSephirah));
        }

        internal static bool TryEquip(BookModel book, LorId id, out string message)
        {
            if (!ShopSave.Readable) { message = ShopText.Get("SaveUnavailable"); return false; }
            message = ShopText.Get("CannotEquip");
            if (busy || !CanEditBook(book)) return false;
            var stored = ShopSave.Current;
            stored.Slots.TryGetValue(book, out var before);
            if (before == id) { message = null; return true; }
            if (id != null && (ShopCatalog.FindAccessory(id) == null || stored.Available(id) <= 0 ||
                (session != null && session.State.Available(id) <= 0))) return false;
            var next = stored.Copy();
            if (id == null) next.Slots.Remove(book);
            else next.Slots[book] = id;
            busy = true;
            try
            {
                ShopSave.Persist(next);
                if (session != null) session.State.Slots = new Dictionary<BookModel, LorId>(next.Slots);
                message = null;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[B.E.P LibraryShop] Could not save equipment: " + e);
                message = ShopText.Get("SaveFailed");
                return false;
            }
            finally { busy = false; }
        }

        private static bool SaveTrades(TradeSession trade, out string message)
        {
            message = InvalidItem;
            if (busy || !ShopSave.Readable) return false;
            busy = true;
            var undo = new Stack<Action>();
            try
            {
                // A detached session can outlive an equipment change in the library.
                foreach (var group in trade.State.Slots.Values.GroupBy(id => id))
                    if (group.Count() > trade.State.Total(group.Key))
                        throw new InvalidOperationException("Some copies pending sale are now equipped.");
                if (trade.CardChanges.Count > 0) ApplyCards(trade.CardChanges, undo);
                if (trade.BookPurchases.Count > 0) ApplyBooks(trade.BookPurchases, undo);
                if (trade.Symbols.Count > 0) ApplySymbols(trade.Symbols, undo);
                ShopSave.Persist(trade.State);
                message = null;
                return true;
            }
            catch (Exception e)
            {
                while (undo.Count > 0) undo.Pop()();
                Debug.LogError("[B.E.P LibraryShop] Could not commit shop session: " + e);
                message = ShopText.Get("SaveFailed");
                return false;
            }
            finally { busy = false; }
        }

        private static void ApplySymbols(HashSet<LorId> symbols, Stack<Action> undo)
        {
            // The symbol module owns the permanent unlock and its save record.
            foreach (var id in symbols)
            {
                if (BattleSymbolServices.CanUnlock?.Invoke() != true ||
                    BattleSymbolServices.IsUnlocked?.Invoke(id) != false || BattleSymbolServices.Resolve?.Invoke(id) == null)
                    throw new InvalidOperationException("Battle symbol availability changed before checkout.");
                undo.Push(BattleSymbolServices.Unlock?.Invoke(id)
                    ?? throw new InvalidOperationException("Could not unlock battle symbol."));
            }
        }

        private static void ApplyCards(Dictionary<LorId, int> changes, Stack<Action> undo)
        {
            var stock = Stock;
            var rows = stock.ToArray();
            var counts = rows.Select(row => row?.num ?? 0).ToArray();
            undo.Push(() => {
                for (int i = 0; i < rows.Length; i++) if (rows[i] != null) rows[i].num = counts[i];
                stock.Clear();
                stock.AddRange(rows);
            });
            // Ruina looks up each ID inside AddCard/RemoveCard. Index the native
            // rows for our pre- and post-checks so only the native lookups repeat.
            var original = rows.Where(row => row?.ClassInfo != null && changes.ContainsKey(row.GetID()))
                .ToDictionary(row => row.GetID());
            var expected = new Dictionary<LorId, int>(changes.Count);
            foreach (var change in changes)
            {
                original.TryGetValue(change.Key, out var row);
                var card = row?.ClassInfo ?? ItemXmlDataList.instance.GetCardItem(change.Key, true);
                int quantity = checked((row?.num ?? 0) + change.Value);
                if (!Tradable(card) || quantity < 0) throw new InvalidOperationException("Combat page stock changed.");
                if (change.Value > 0 && change.Value > CombatPageCapacity.Remaining(change.Key, row?.num ?? 0))
                    throw new InvalidOperationException("Combat page ownership limit reached before checkout.");
                expected.Add(change.Key, quantity);
            }
            foreach (var change in changes)
            {
                if (change.Value > 0) Inventory.AddCard(change.Key, change.Value);
                else if (!Inventory.RemoveCard(change.Key, -change.Value)) throw new InvalidOperationException("Card was not removed.");
            }
            foreach (var row in Stock)
            {
                if (row?.ClassInfo == null) continue;
                var id = row.GetID();
                if (!changes.ContainsKey(id)) continue;
                if (!expected.TryGetValue(id, out int quantity) || row.num != quantity)
                    throw new InvalidOperationException("Unexpected combat page quantity after transaction.");
                expected.Remove(id);
            }
            if (expected.Values.Any(quantity => quantity != 0))
                throw new InvalidOperationException("Missing combat page after transaction.");
        }

        private static void ApplyBooks(Dictionary<LorId, int> purchases, Stack<Action> undo)
        {
            var before = new HashSet<BookModel>(Books.GetBookList_equip());
            var unlocked = Skins(Singleton<CustomCoreBookInventoryModel>.Instance);
            var skins = unlocked.ToArray();
            int nextInstance = NextBook(Books);
            undo.Push(() => {
                foreach (var book in Books.GetBookList_equip().Where(book => !before.Contains(book))) Books.RemoveBook(book);
                unlocked.Clear();
                unlocked.AddRange(skins);
                NextBook(Books) = nextInstance;
            });
            foreach (var purchase in purchases)
            {
                var definition = Singleton<BookXmlList>.Instance.GetData(purchase.Key);
                int expected = checked(Books.GetBookCount(purchase.Key) + purchase.Value);
                if (!Tradable(definition) || expected > definition.Limit)
                    throw new InvalidOperationException("Key page ownership limit changed.");
                for (int i = 0; i < purchase.Value; i++)
                {
                    var created = Books.CreateBook(purchase.Key);
                    if (created == null || created.BookId != purchase.Key || before.Contains(created) ||
                        Books.GetBookByInstanceId(created.instanceId) != created)
                        throw new InvalidOperationException("Could not grant key page.");
                }
                if (Books.GetBookCount(purchase.Key) != expected)
                    throw new InvalidOperationException("Unexpected key page quantity after purchase.");
            }
        }

        private static string InvalidItem => ShopText.Get("UnavailableForTrade");
    }
}
