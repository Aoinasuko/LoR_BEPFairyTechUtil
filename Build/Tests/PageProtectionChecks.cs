using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using BEPFTU.Base;
using BEPPageAppend;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;

internal static class PageProtectionChecks
{
    internal static void Run()
    {
        var harmony = new Harmony("bep.tests.page-protection");
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "BEP-Blank-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            harmony.CreateClassProcessor(typeof(PageProtection.LookupCard)).Patch();
            harmony.CreateClassProcessor(typeof(PageProtection.LookupBook)).Patch();
            Check(folder);
        }
        finally
        {
            PageProtection.IsRegistered = null;
            DisabledAppend.Reset();
            harmony.UnpatchSelf();
            Directory.Delete(folder, true);
        }
        Console.WriteLine("PASS protected exploration IDs, disabled PageAppend, stock, decks, legacy projection and reactivation.");
    }

    private static SaveData Map(params object[] values)
    {
        var data = new SaveData(SaveDataType.Dictionary);
        for (int i = 0; i < values.Length; i += 2)
        {
            var value = values[i + 1];
            data.AddData((string)values[i], value as SaveData ?? (value is int n ? new SaveData(n) : new SaveData((string)value)));
        }
        return data;
    }

    private static IEnumerable<SaveData> Rows(this SaveData list)
    {
        foreach (SaveData item in list) yield return item;
    }

    private static SaveData List(params SaveData[] values)
    {
        var data = new SaveData(SaveDataType.List);
        foreach (var value in values) data.AddToList(value);
        return data;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Check(string folder)
    {
        const string append = PageProtection.AppendId, exploration = PageProtection.ExplorationId;
        const string link = append + ".revision.v2";
        var cards = ItemXmlDataList.instance;
        var books = Singleton<BookXmlList>.Instance;
        var explore = new LorId(exploration, 44);
        var fused = new LorId(append, 44);
        cards.InitCardInfo(new List<DiceCardXmlInfo>());
        books.Init(new List<BookXmlInfo>());
        DisabledAppend.Reset();
        var blank = cards.GetCardItem(explore);
        var broken = books.GetData(explore, false);
        Program.Require(PageProtection.IsBlank(blank) && blank.id == explore && !blank.isError &&
            PageProtection.IsBroken(broken) && broken.id == explore && !broken.isError && broken.canNotEquip,
            "Missing exploration definition was exposed to the native deletion prompt.");
        Program.Require(cards.GetCardItem(new LorId("other", 44)).isError && books.GetData(new LorId("other", 44)).isError &&
            cards.GetCardItem(fused, true) == null, "Unrelated content or unallocated recipe IDs were masked.");

        var id = Map("pid", 7, "_id", 44);
        var recipe = Map("slot", 44, "name", "Test recipe");
        var legacy = Map("customStorage", Map(SaveProjection.LegacyRecipes, List(recipe), "other", 123),
            "inventory", Map("cardList", List(Map("id", id, "num", 3))),
            "bookInventory", Map("bookList", List(Map("id", 10, "instanceId", 17, "deck4", List(new SaveData(10), id)))),
            "deckList", Map("deckList", List(Map("name", "First", "deck", List(id)))),
            "packageIdTable", Map(append, 7));
        var loaded = DisabledAppend.Load(legacy, folder);
        var print = cards.GetCardItem(fused, true);
        Program.Require(PageProtection.IsBlank(print) && print.id == fused && !ReferenceEquals(print, blank), "Merged two blank pages.");
        var inv = Singleton<InventoryModel>.Instance;
        var manager = Singleton<SaveManager>.Instance;
        manager.errorLog.Clear();
        inv.LoadFromSaveData(loaded.GetData("inventory"));
        Program.Require(inv.GetCardCount(fused) == 3 && manager.errorLog.Count == 0, "Blank stack became an invalid item.");
        inv.RemoveAllErrorCard();
        Program.Require(inv.GetCardCount(fused) == 3, "Purged protected page.");
        DisabledAppend.Save(2, loaded, folder);
        var storage = loaded.GetData("customStorage");
        Program.Require(storage.GetInt("other") == 123 && storage.GetData(SaveProjection.LegacyRecipes) == null &&
            loaded.GetData("packageIdTable").GetData(append) == null && loaded.GetData("inventory").GetData("cardList").GetListCount() == 0,
            "Disabled module leaked inventory or lost other storage.");
        string token = storage.GetString(link);
        DisabledAppend.Reset();
        var again = DisabledAppend.Load(loaded, folder);
        Program.Require(PageProtection.IsBlank(cards.GetCardItem(fused)) &&
            again.GetData("inventory").GetData("cardList").Rows().Single().GetInt("num") == 3,
            "Second disabled load did not restore the same stack.");
        DisabledAppend.Save(2, again, folder);
        var payload = Sidecar.ReadFrom(folder, again.GetData("customStorage").GetString(link));
        Program.Require(payload.GetData("recipes").Rows().Single().GetString("name") == "Test recipe" &&
            payload.GetData("pages").GetData("decks").GetListCount() == 2, "Lost deck/preset or recipe on disabled re-save.");
        DisabledAppend.Reset();
        var real = new DiceCardXmlInfo(fused);
        cards.InitCardInfo(new List<DiceCardXmlInfo> { real, new DiceCardXmlInfo(explore) });
        books.Init(new List<BookXmlInfo> { new BookXmlInfo { workshopID = exploration, _id = explore.id } });
        PageProtection.IsRegistered = card => ReferenceEquals(card, real);
        SaveProjection.Restore(again, payload.GetData("pages"));
        var deck = again.GetData("bookInventory").GetData("bookList").Rows().Single().GetData("deck4");
        Program.Require(!PageProtection.IsBlank(cards.GetCardItem(explore)) && !PageProtection.IsBroken(books.GetData(explore)) &&
            ReferenceEquals(real, cards.GetCardItem(fused)) && deck.GetListCount() == 2 &&
            new SaveProjection.PackageIds(again).Decode(deck.Rows().Last()) == fused &&
            again.GetData("customStorage").GetString(link) == token, "Reactivated pages lost their identity or position.");
    }
}
