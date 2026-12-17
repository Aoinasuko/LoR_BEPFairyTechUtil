using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using BEPFTU.Base;
using BEPFTU.PageExplorationBattle;
using HarmonyLib;
using LOR_DiceSystem;

internal static class PageSalePriceChecks
{
    internal static void Run()
    {
        var rarities = new[] { Rarity.Common, Rarity.Uncommon, Rarity.Rare, Rarity.Unique };
        void Check(int[] chapters, params int[] expected)
        {
            foreach (int chapter in chapters)
                Program.Require(rarities.Select(r => ExplorationServices.PageSalePrice(chapter, r)).SequenceEqual(expected),
                    "Unexpected page sale prices for chapter " + chapter);
        }
        Check(new[] { -1, 0, 1, 2, 8, int.MaxValue }, 1, 2, 5, 10);
        Check(new[] { 3, 4 }, 2, 4, 10, 20);
        Check(new[] { 5, 6 }, 3, 6, 20, 50);
        Check(new[] { 7 }, 5, 10, 30, 100);
        Program.Require(ExplorationServices.PageSalePrice(7, Rarity.Special) == 1 &&
            ExplorationServices.PageSalePrice(7, (Rarity)99) == 1 &&
            rarities.Select(ExplorationServices.BasePoints).SequenceEqual(new[] { 1, 2, 5, 10 }),
            "Unknown rarities or base rates changed.");

        // Skip BookModel's Unity-dependent skin selection.
        var book = (BookModel)FormatterServices.GetUninitializedObject(typeof(BookModel));
        AccessTools.Field(typeof(BookModel), "_classInfo").SetValue(book,
            new BookXmlInfo { Chapter = 7, Rarity = Rarity.Unique });
        var card = new CombatPage { Page = new GeneratedCard { Danger = 5, Rarity = Rarity.Rare } };
        Program.Require(PageSale.SaleTotal(new[] { book }, new Dictionary<CombatPage, int> { [card] = 3 }) == 160,
            "Exploration sales must use each Key Page and Combat Page's own threat level.");
        CheckCart();
        Console.WriteLine("PASS page and accessory sale prices, exploration sales, single sales and bulk quotes.");
    }

    private static void CheckCart()
    {
        var shop = Assembly.Load("BEPFTU.Shop");
        var economy = shop.GetType("BEPLibraryShop.ShopEconomy", true);
        var state = AccessTools.Field(shop.GetType("BEPLibraryShop.ShopSave", true), "Current");
        var catalog = shop.GetType("BEPLibraryShop.ShopCatalog", true);
        var accessories = (IDictionary)AccessTools.Field(catalog, "accessories").GetValue(null);
        var id = new LorId("test.accessory", 710);
        var previous = new Dictionary<FieldInfo, object>();
        void Replace(FieldInfo field, object value)
        {
            previous.Add(field, field.GetValue(null));
            field.SetValue(null, value);
        }
        object Call(string name, params object[] args) => AccessTools.Method(economy, name).Invoke(null, args);
        int Balance() => (int)AccessTools.Property(economy, "Balance").GetValue(null);
        int Amount(object target, string field) => (int)AccessTools.Field(target.GetType(), field).GetValue(target);
        try
        {
            Replace(state, Activator.CreateInstance(state.FieldType, true));
            Replace(AccessTools.Field(economy, "session"), null);
            Replace(AccessTools.Field(economy, "lastToken"), 0);
            Replace(AccessTools.Field(typeof(TextDataModel), "_isLoaded"), true);
            Replace(AccessTools.Field(typeof(TextDataModel), "_dic"), new[] { "UnavailableForTrade", "BulkSaleChanged" }
                .ToDictionary(key => "bep.libraryshop." + key, key => key));
            var inventory = new InventoryModel();
            inventory.Init();
            Replace(AccessTools.Field(typeof(Singleton<InventoryModel>), "_instance"), inventory);
            var star = new DiceCardXmlInfo(new LorId(1)) { Chapter = 6, Rarity = Rarity.Unique };
            var unknown = new DiceCardXmlInfo(new LorId("test", 1)) { Chapter = 9, Rarity = Rarity.Rare };
            var stock = inventory.GetCardListOrigin();
            stock.Add(new DiceCardItemModel(star) { num = 3 });
            stock.Add(new DiceCardItemModel(unknown) { num = 2 });
            var def = shop.GetType("BEPLibraryShop.AccessoryDef", true);
            var accessory = Activator.CreateInstance(def, true);
            var scripts = shop.GetType("BEPLibraryShop.AccessoryScripts", true);
            AccessTools.Field(def, "PackageScripts").SetValue(accessory,
                AccessTools.Constructor(scripts, new[] { typeof(string), typeof(string) })
                    .Invoke(new object[] { "bep.libraryshop", ModPaths.ModRoot }));
            AccessTools.Field(def, "Id").SetValue(accessory, id);
            AccessTools.Field(def, "ScriptId").SetValue(accessory, "710");
            AccessTools.Field(def, "Chapter").SetValue(accessory, 7);
            AccessTools.Field(def, "Rarity").SetValue(accessory, Rarity.Unique);
            accessories.Add(id, accessory);
            ((Dictionary<LorId, int>)AccessTools.Field(state.FieldType, "Owned").GetValue(state.GetValue(null))).Add(id, 2);
            Call("OpenSession");
            var rows = ((IEnumerable)Call("Sellable")).Cast<object>().ToList();
            Program.Require(rows.Count == 3 && Amount(rows[0], "Price") == 50 && Amount(rows[1], "Price") == 5 &&
                Amount(rows[2], "Price") == 100,
                "Sale listings used the wrong chapter or conflated equal page numbers across mods.");
            star.Chapter = 7;
            Program.Require(!(bool)Call("TrySell", rows[0], 2, null) && Balance() == 0,
                "A single sale accepted a price different from the displayed price.");
            star.Chapter = 6;
            Program.Require((bool)Call("TrySell", rows[0], 2, null) && Balance() == 100,
                "A single sale used the wrong price or quantity.");
            Program.Require((bool)Call("TrySell", rows[2], 1, null) && Balance() == 200,
                "The accessory sale ignored its chapter.");
            object Quote()
            {
                var args = new[] { Call("Sellable"), null, null, null };
                Program.Require((bool)Call("TryQuoteBulkSale", args), "Could not quote the remaining stock.");
                return args[2];
            }
            var quote = Quote();
            Program.Require(Amount(quote, "TotalCount") == 4 && Amount(quote, "TotalPP") == 160,
                "Bulk confirmation did not reflect pending sales and mixed threat levels.");
            star.Chapter = 7;
            Program.Require(!(bool)Call("TryConfirmBulkSale", quote, null) && Balance() == 200,
                "A stale bulk quote was committed after a price change.");
            Program.Require((bool)Call("TryConfirmBulkSale", Quote(), null) && Balance() == 410 &&
                !((IEnumerable)Call("Sellable")).Cast<object>().Any() && stock[0].num == 3 && stock[1].num == 2,
                "The confirmed total differed from the credit or modified native stock before checkout.");
        }
        finally
        {
            accessories.Remove(id);
            foreach (var pair in previous) pair.Key.SetValue(null, pair.Value);
        }
    }
}
