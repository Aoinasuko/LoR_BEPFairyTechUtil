using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Xml;
using BEPFTU.Base;
using HarmonyLib;
using LOR_DiceSystem;

internal static class ShopPurchaseChecks
{
    internal static void Run()
    {
        var shop = Assembly.Load("BEPFTU.Shop");
        var catalog = shop.GetType("BEPLibraryShop.ShopCatalog", true);
        var products = (IList)AccessTools.Field(catalog, "products").GetValue(null);
        var previous = products.Cast<object>().ToArray();
        var accessories = (IDictionary)AccessTools.Field(catalog, "accessories").GetValue(null);
        var cards = AccessTools.Field(typeof(ItemXmlDataList), "_instance");
        var books = AccessTools.Field(typeof(Singleton<BookXmlList>), "_instance");
        var oldCards = cards.GetValue(null);
        var oldBooks = books.GetValue(null);
        var oldResolver = BattleSymbolServices.Resolve;
        var item = new LorId("test.provider", 7);
        var missing = new LorId("removed.provider", 7);
        try
        {
            products.Clear();
            cards.SetValue(null, new ItemXmlDataList());
            books.SetValue(null, new BookXmlList());
            void LoadPages(DiceCardXmlInfo card, BookXmlInfo book)
            {
                ItemXmlDataList.instance.InitCardInfo(new List<DiceCardXmlInfo> { card });
                Singleton<BookXmlList>.Instance.Init(new List<BookXmlInfo> { book });
            }
            var validCard = new DiceCardXmlInfo(item);
            var validBook = new BookXmlInfo { workshopID = item.packageId, _id = item.id };
            LoadPages(validCard, validBook);
            accessories.Add(item, Activator.CreateInstance(shop.GetType("BEPLibraryShop.AccessoryDef", true), true));
            BattleSymbolServices.Resolve = id => id == item ? new GiftModel(new GiftXmlInfo { id = id.id }) : null;

            var state = shop.GetType("BEPLibraryShop.ShopState", true);
            var original = Activator.CreateInstance(state, true);
            Dictionary<LorId, int> Counts(object value, string field) =>
                (Dictionary<LorId, int>)AccessTools.Field(state, field).GetValue(value);
            var history = Counts(original, "OfferPurchases");
            var sold = AccessTools.Field(state, "SoldBattlePages");
            var points = AccessTools.Field(state, "Points");
            points.SetValue(original, 42);
            Counts(original, "Owned").Add(missing, 3);
            ((HashSet<LorId>)sold.GetValue(original)).Add(missing);
            history.Add(new LorId("removed.seller", 1), 2);
            foreach (string kind in new[] { "BattlePage", "KeyPage", "Accessory", "BattleSymbol" })
            {
                foreach (string provider in new[] { item.packageId, missing.packageId })
                {
                    int id = products.Count + 1;
                    var doc = new XmlDocument { XmlResolver = null };
                    doc.LoadXml($"<Product id='{id}' kind='{kind}' packageId='{provider}' itemId='7' price='10' purchaseLimit='2'>" +
                        "<Unlock gameClear='true'><SoldBattlePage id='9'/></Unlock></Product>");
                    products.Add(AccessTools.Method(catalog, "ReadProduct").Invoke(null, new object[] { doc.DocumentElement, "test.seller" }));
                    history.Add(new LorId("test.seller", id), 2);
                }
            }

            object Reload(object source) => AccessTools.Method(state, "Decode").Invoke(null,
                new[] { AccessTools.Method(state, "Encode").Invoke(source, null) });
            var restored = Reload(original);
            var kept = Counts(restored, "OfferPurchases");
            Program.Require(kept.Count == 4 && new[] { 1, 3, 5, 7 }.All(id => kept[new LorId("test.seller", id)] == 2),
                "Only missing sellers or target definitions should reset purchase limits, including for locked and sold-out offers.");
            Program.Require((int)points.GetValue(restored) == 42 && Counts(restored, "Owned")[missing] == 3 &&
                ((HashSet<LorId>)sold.GetValue(restored)).SetEquals(new[] { missing }),
                "Resetting missing offers changed points, accessories or sales history.");
            BattleSymbolServices.Resolve = null;
            kept = Counts(Reload(restored), "OfferPurchases");
            Program.Require(kept.Count == 3 && !kept.ContainsKey(new LorId("test.seller", 7)),
                "An absent symbol module should reset only its own purchase history.");
            var blank = PageProtection.RememberBlank(item);
            var broken = PageProtection.BrokenBook(item);
            LoadPages(blank, broken);
            var whileMissing = Reload(restored);
            kept = Counts(whileMissing, "OfferPurchases");
            Program.Require(kept.Count == 1 && kept[new LorId("test.seller", 5)] == 2,
                "Placeholder pages should reset purchases without affecting accessories with the same ID.");
            var economy = shop.GetType("BEPLibraryShop.ShopEconomy", true);
            bool Tradable(object page) => (bool)AccessTools.Method(economy, "Tradable", new[] { page.GetType() })
                .Invoke(null, new[] { page });
            // BookModel's constructor uses UnityEngine.Random to choose a character skin.
            var bookModel = (BookModel)FormatterServices.GetUninitializedObject(typeof(BookModel));
            AccessTools.Field(typeof(BookModel), "_classInfo").SetValue(bookModel, broken);
            Program.Require(!Tradable(blank) && !Tradable(broken) &&
                AccessTools.Method(state, "BookKey").Invoke(null, new object[] { bookModel, false }) == null,
                "Placeholder pages must not be traded or retain accessory slots.");
            LoadPages(validCard, validBook);
            Program.Require(Tradable(validCard) && Tradable(validBook) && Counts(Reload(whileMissing), "OfferPurchases").Count == 1,
                "Restoring real pages after saving should allow trading without reviving stale purchase limits.");
        }
        finally
        {
            ((IDictionary)AccessTools.Field(typeof(PageProtection), "Blanks").GetValue(null)).Remove(item);
            products.Clear();
            foreach (var product in previous) products.Add(product);
            accessories.Remove(item);
            cards.SetValue(null, oldCards);
            books.SetValue(null, oldBooks);
            BattleSymbolServices.Resolve = oldResolver;
        }
        Console.WriteLine("PASS shop purchase history after removing offers and item providers.");
    }
}
