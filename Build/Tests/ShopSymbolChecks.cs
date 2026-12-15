using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;

internal static class ShopSymbolChecks
{
    internal static void Run()
    {
        var shop = Assembly.Load("BEPFTU.Shop");
        var catalog = shop.GetType("BEPLibraryShop.ShopCatalog", true);
        var economy = shop.GetType("BEPLibraryShop.ShopEconomy", true);
        var current = AccessTools.Field(shop.GetType("BEPLibraryShop.ShopSave", true), "Current");
        var services = typeof(BEPFTU.Base.Features).Assembly.GetType("BEPFTU.Base.BattleSymbolServices", true);
        var hooks = new[] { "Resolve", "CanUnlock", "IsUnlocked", "Unlock" }
            .ToDictionary(name => name, name => AccessTools.Property(services, name));
        var oldHooks = hooks.Values.ToDictionary(property => property, property => property.GetValue(null));
        var products = (IList)AccessTools.Field(catalog, "products").GetValue(null);
        var previous = products.Cast<object>().ToArray();
        var oldState = current.GetValue(null);
        var session = AccessTools.Field(economy, "session");
        var oldSession = session.GetValue(null);
        var token = AccessTools.Field(economy, "lastToken");
        var oldToken = token.GetValue(null);
        var loaded = AccessTools.Field(typeof(TextDataModel), "_isLoaded");
        var texts = AccessTools.Field(typeof(TextDataModel), "_dic");
        var oldLoaded = loaded.GetValue(null);
        var oldTexts = texts.GetValue(null);
        try
        {
            // Provide only the messages used by these transactions, without starting Unity's text loader.
            loaded.SetValue(null, true);
            texts.SetValue(null, new[] { "UnavailableForTrade", "SymbolUnlocked", "SymbolUnavailable", "InsufficientPoints" }
                .ToDictionary(key => "bep.libraryshop." + key, key => key));
            var state = Activator.CreateInstance(current.FieldType, true);
            var points = AccessTools.Field(current.FieldType, "Points");
            points.SetValue(state, 100);
            current.SetValue(null, state);
            session.SetValue(null, null);
            products.Clear();
            void Add(string owner, string xml)
            {
                var doc = new XmlDocument { XmlResolver = null };
                doc.LoadXml(xml);
                products.Add(AccessTools.Method(catalog, "ReadProduct").Invoke(null, new object[] { doc.DocumentElement, owner }));
            }
            Add("provider", "<Product id='1' kind='BattleSymbol' itemId='7' price='30' purchaseLimit='4'/>");
            Add("seller", "<Product id='2' kind='BattleSymbol' packageId='provider' itemId='7' price='20'/>");
            Add("seller", "<Product id='3' kind='BattleSymbol' itemId='7' price='75'>" +
                "<Unlock><SoldBattlePage packageId='@origin' id='5'/></Unlock></Product>");
            Add("missing", "<Product id='4' kind='BattleSymbol' itemId='7' price='1'/>");

            object Call(string name, params object[] args) => AccessTools.Method(economy, name).Invoke(null, args);
            object[] Rows(bool symbols) => ((IEnumerable)Call("ForSale", symbols)).Cast<object>().ToArray();
            string Buy(object row)
            {
                var args = new[] { row, null };
                return (bool)Call("TryBuy", args) ? null : (string)args[1] ?? "failed";
            }
            var id = new LorId("provider", 7);
            var granted = new HashSet<LorId>();
            bool readable = false;
            hooks["Resolve"].SetValue(null, null);
            Program.Require(Rows(true).Length == 0, "Disabled symbol module leaked offers.");
            hooks["Resolve"].SetValue(null, new Func<LorId, GiftModel>(key => key.packageId == "missing" ? null :
                new GiftModel(new GiftXmlInfo { id = key.id, Position = GiftPosition.Eye })));
            hooks["CanUnlock"].SetValue(null, new Func<bool>(() => readable));
            hooks["IsUnlocked"].SetValue(null, new Func<LorId, bool>(granted.Contains));
            hooks["Unlock"].SetValue(null, new Func<LorId, Action>(key =>
                granted.Add(key) ? new Action(() => granted.Remove(key)) : null));

            Call("OpenSession");
            var rows = Rows(true);
            Program.Require(rows.Length == 3 && Rows(false).Length == 0 && Buy(rows[0]) == "SymbolUnavailable",
                "Only resolved symbols should appear, and missing save access must block purchases.");
            readable = true;
            var locked = AccessTools.Property(rows[2].GetType(), "IsSaleLocked");
            var sold = (HashSet<LorId>)AccessTools.Field(current.FieldType, "SoldBattlePages")
                .GetValue(AccessTools.Property(economy, "VisibleState").GetValue(null));
            Program.Require((bool)locked.GetValue(rows[2]), "Required page sales were ignored for symbol products.");
            sold.Add(new LorId("", 5));
            Program.Require(!(bool)locked.GetValue(rows[2]), "A pending sale did not unlock the symbol product.");
            Program.Require(Buy(rows[0]) == null && Buy(rows[1]) == "SymbolUnlocked" && Buy(rows[2]) == "InsufficientPoints",
                "Duplicate offers must share the unlock, while the same number in a different package stays independent.");
            var draft = session.GetValue(null);
            var pending = AccessTools.Field(draft.GetType(), "Symbols");
            var clone = AccessTools.Constructor(draft.GetType(), new[] { draft.GetType() }).Invoke(new[] { draft });
            var copies = (HashSet<LorId>)pending.GetValue(clone);
            Program.Require(copies.SetEquals(new[] { id }) && copies != pending.GetValue(draft) &&
                (int)AccessTools.Property(economy, "Balance").GetValue(null) == 70 && (int)points.GetValue(state) == 100 &&
                granted.Count == 0 && (int)Call("SellLimit", rows[0]) == 0,
                "Cart copies must retain pending symbols without mutating the saved PP or roster.");

            // Exercise the same checkout step and undo stack without invoking the native save manager.
            var undo = new Stack<Action>();
            Call("ApplySymbols", copies, undo);
            Call("ResetSession");
            Call("OpenSession");
            Program.Require(granted.SetEquals(copies) && Buy(rows[1]) == "SymbolUnlocked" && undo.Count == 1,
                "A checked-out unlock must block every offer even after the cart is gone.");
            undo.Pop()();
            Program.Require(granted.Count == 0 && (int)AccessTools.Property(economy, "Balance").GetValue(null) == 100,
                "Failed checkout did not restore the library state.");
        }
        finally
        {
            foreach (var pair in oldHooks) pair.Key.SetValue(null, pair.Value);
            current.SetValue(null, oldState);
            session.SetValue(null, oldSession);
            token.SetValue(null, oldToken);
            products.Clear();
            foreach (var item in previous) products.Add(item);
            loaded.SetValue(null, oldLoaded);
            texts.SetValue(null, oldTexts);
        }
        Console.WriteLine("PASS symbol shop offers, cart isolation, duplicate purchases and rollback.");
    }
}
