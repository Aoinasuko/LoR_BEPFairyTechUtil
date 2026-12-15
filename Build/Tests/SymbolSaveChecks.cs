using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BEPFTU.Base;
using BEPFTU.CustomBattleSymbol;
using BEPFTU.SwapLibrarian;
using GameSave;
using HarmonyLib;

internal static class SymbolSaveChecks
{
    internal static void Run()
    {
        string folder = Path.Combine(Path.GetTempPath(), "BEPFTU-Symbols-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var patches = new Harmony("bep.fairytechutil.tests.symbolsave");
        var field = AccessTools.Field(typeof(Singleton<GiftXmlList>), "_instance");
        var original = field.GetValue(null);
        var library = AccessTools.Field(typeof(LibraryModel), "_instance");
        var previous = library.GetValue(null);
        try
        {
            library.SetValue(null, null);
            field.SetValue(null, new GiftXmlList());
            Singleton<GiftXmlList>.Instance.Init(new List<GiftXmlInfo> { new GiftXmlInfo { id = 11, Position = GiftPosition.Eye } });
            foreach (var type in new[] { typeof(Persistence.TrackReplacement), typeof(Persistence.ProjectGifts),
                typeof(Persistence.RestoreGifts), typeof(LibraryUnlocks.Replace) }) patches.CreateClassProcessor(type).Patch();
            CheckRoster(folder);
            CheckUnlocks(folder);
        }
        finally
        {
            patches.UnpatchSelf();
            field.SetValue(null, original);
            Persistence.Load(new SaveData(), folder);
            library.SetValue(null, previous);
            foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
            Directory.Delete(folder);
        }
        Console.WriteLine("PASS battle symbol acquisition, projection, revisions, swaps, library purchases and rollback.");
    }

    private static SymbolDefinition Define(string package, GiftPosition position)
    {
        var symbol = new SymbolDefinition { Id = new LorId(package, 11), Info = new GiftXmlInfo { Position = position } };
        Program.Require(Catalog.Register(symbol), "Could not register test symbol.");
        return symbol;
    }

    private static SaveData Library(params (string floor, UnitDataModel owner)[] entries)
    {
        var root = new SaveData();
        var floors = new SaveData();
        root.AddData("floorList", floors);
        foreach (var entry in entries)
        {
            var floor = new SaveData();
            var units = new SaveData();
            var assistant = new SaveData();
            assistant.AddData("giftInventory", entry.owner.giftInventory.GetSaveData());
            units.AddToList(new SaveData());
            units.AddToList(assistant);
            floor.AddData("unitList", units);
            floors.AddData(entry.floor, floor);
        }
        return root;
    }

    private static SaveData RoundTrip(SaveData root)
    {
        var data = new SaveData();
        data.LoadFromSerializedData(root.GetSerializedData());
        return data;
    }

    private static SaveData Gifts(SaveData root, string floor)
    {
        foreach (SaveData unit in root.GetData("floorList").GetData(floor).GetData("unitList"))
            if (unit.GetData("giftInventory") != null) return unit.GetData("giftInventory");
        throw new InvalidDataException("Missing test librarian.");
    }

    private static string Revision(SaveData data) => data.GetData("customStorage")?.GetString(Persistence.Key);

    private static void CheckUnlocks(string folder)
    {
        var symbol = Define("symbols.save.shop", GiftPosition.Eye);
        var id = symbol.Id;
        var first = SwapLibrarianChecks.Floor(SephirahType.Malkuth);
        var second = SwapLibrarianChecks.Floor(SephirahType.Yesod);
        var floors = (List<LibraryFloorModel>)AccessTools.Field(typeof(LibraryModel), "_floorList").GetValue(LibraryModel.Instance);
        floors.AddRange(new[] { first, second });
        var slots = AccessTools.Field(typeof(LibraryFloorModel), "_unitDataList");
        var units = floors.SelectMany(f => (List<UnitDataModel>)slots.GetValue(f)).ToList();
        foreach (var unit in units) unit.giftInventory = new GiftInventory(unit);
        Program.Require(!LibraryUnlocks.CanUnlock() && LibraryUnlocks.Unlock(id) == null,
            "An unreadable symbol revision allowed checkout.");
        Persistence.Load(new SaveData(), folder);

        var owner = units[1];
        Program.Require(BattleSymbols.TryGrant(owner, id) && BattleSymbols.TryEquip(owner, id), "Missing personal reward.");
        var worn = owner.giftInventory.GetEquippedList().Single();
        worn.isShowEquipGift = false;
        var personal = Library(("Malkuth", owner));
        Persistence.Save(personal, folder);
        Program.Require(!LibraryUnlocks.IsUnlocked(id) && LibraryUnlocks.CanUnlock(),
            "A personal reward incorrectly unlocked the whole library.");

        var undo = LibraryUnlocks.Unlock(id);
        Program.Require(undo != null && LibraryUnlocks.IsUnlocked(new LorId(id.packageId, id.id)) &&
            LibraryUnlocks.Unlock(id) == null && units.All(u => u.giftInventory.GetGifts().Single().ClassInfo == symbol.Info) &&
            units.Where(u => u != owner).All(u => !BattleSymbols.HasSymbol(u, id, true)),
            "Purchase failed to cover unopened slots or granted duplicate or equipped gifts.");
        undo();
        Program.Require(!LibraryUnlocks.IsUnlocked(id) && owner.giftInventory.GetEquippedList().Single() == worn &&
            !worn.isShowEquipGift && units.Where(u => u != owner).All(u => !BattleSymbols.HasSymbol(u, id)),
            "Undo changed pre-existing equipment or left newly purchased gifts.");
        units.Last().giftInventory = null;
        Program.Require(LibraryUnlocks.Unlock(id) == null && !LibraryUnlocks.IsUnlocked(id) &&
            !BattleSymbols.HasSymbol(units[0], id), "Incomplete grant did not roll back the entire purchase.");
        units.Last().giftInventory = new GiftInventory(units.Last());

        Program.Require(LibraryUnlocks.Unlock(id) != null, "Retry after rollback failed.");
        var purchase = Library(("Malkuth", owner));
        Persistence.Save(purchase, folder);
        purchase = RoundTrip(purchase);
        Program.Require(SymbolArchive.Read(folder, Revision(purchase)).Unlocks.SetEquals(new[] { id }) &&
            Gifts(purchase, "Malkuth").GetData("equipList").GetListCount() == 0, "Purchase was not isolated in the symbol save.");
        Persistence.Load(RoundTrip(personal), folder);
        Program.Require(!LibraryUnlocks.IsUnlocked(id), "An old save inherited a later purchase.");

        foreach (var unit in units) unit.giftInventory = new GiftInventory(unit);
        Persistence.Load(purchase, folder);
        owner.giftInventory.LoadFromSaveData(Gifts(purchase, "Malkuth"));
        LibraryUnlocks.ApplyAll();
        Program.Require(LibraryUnlocks.IsUnlocked(id) && units.All(u => u.giftInventory.GetGifts().Count == 1) &&
            !owner.giftInventory.GetEquippedList().Single().isShowEquipGift, "Restore lost the unlock or overwrote equipment.");

        var detached = SwapLibrarianChecks.Floor(SephirahType.Hod);
        var recruit = detached.GetUnitDataList()[1];
        recruit.giftInventory = new GiftInventory(recruit);
        detached.SetUnitData(1, recruit);
        Program.Require(!BattleSymbols.HasSymbol(recruit, id), "Temporary floor received a permanent purchase.");
        var active = AccessTools.Property(typeof(ExplorationServices), nameof(ExplorationServices.Active));
        active.SetValue(null, true);
        try
        {
            var temporary = Library();
            Persistence.Load(temporary, folder);
            Persistence.Save(temporary, folder);
            first.SetUnitData(2, recruit);
            Program.Require(!LibraryUnlocks.CanUnlock() && !LibraryUnlocks.IsUnlocked(id) &&
                !BattleSymbols.HasSymbol(recruit, id) && Revision(temporary) == null, "Exploration inherited permanent unlocks.");
        }
        finally { active.SetValue(null, false); }
        first.SetUnitData(2, recruit);
        Program.Require(BattleSymbols.HasSymbol(recruit, id) && !BattleSymbols.HasSymbol(recruit, id, true),
            "New librarian missed the purchase after Exploration.");

        var missing = new SymbolArchive();
        var absent = new LorId("symbols.save.shop.absent", 11);
        missing.Unlocks.Add(absent);
        var storage = new SaveData();
        storage.AddData(Persistence.Key, new SaveData(missing.Write(folder)));
        var sparse = Library();
        sparse.AddData("customStorage", storage);
        Persistence.Load(sparse, folder);
        var next = Library();
        Persistence.Save(next, folder);
        Program.Require(Revision(next) == Revision(sparse) && LibraryUnlocks.Unlock(absent) == null,
            "An absent provider lost its purchase or allowed another checkout.");
        Define(absent.packageId, GiftPosition.Ear);
        Persistence.Load(RoundTrip(next), folder);
        LibraryUnlocks.ApplyAll();
        Program.Require(BattleSymbols.HasSymbol(recruit, absent), "A restored provider did not recover a purchase.");
    }

    private static void CheckRoster(string folder)
    {
        var eye = Define("symbols.save.eye", GiftPosition.Eye);
        var mask = Define("symbols.save.mask", GiftPosition.Mask);
        var spare = Define("symbols.save.spare", GiftPosition.Eye);
        var first = SwapLibrarianChecks.Floor(SephirahType.Malkuth);
        var second = SwapLibrarianChecks.Floor(SephirahType.Yesod);
        var unit = first.GetUnitDataList()[1];
        var other = second.GetUnitDataList()[1];
        var inventory = unit.giftInventory = new GiftInventory(unit);
        other.giftInventory = new GiftInventory(other);
        var old = inventory.AddGift(11);
        Program.Require(inventory.Equip(old), "Cannot equip original gift.");
        old.isShowEquipGift = false;
        foreach (var symbol in new[] { spare, eye, mask })
            Program.Require(BattleSymbols.TryGrant(unit, symbol.Id) && BattleSymbols.TryEquip(unit, symbol.Id) &&
                !BattleSymbols.TryGrant(unit, symbol.Id), "Acquisition, duplicate or equip failed.");
        inventory.GetEquippedList().Single(g => g.ClassInfo == eye.Info).isShowEquipGift = false;
        var names = new SaveData();
        names.AddData("prefixID", new SaveData(mask.Info.id));
        names.AddData("postfixID", new SaveData(11));
        Persistence.SafeTitles.Postfix(names);
        Program.Require(names.GetInt("prefixID") == 0 && names.GetInt("postfixID") == 11,
            "A native title exposed a custom ID or lost a standard title.");

        SaveData Save()
        {
            var root = Library(("Malkuth", first.GetUnitDataList()[1]), ("Yesod", second.GetUnitDataList()[1]));
            Persistence.Save(root, folder);
            return RoundTrip(root);
        }
        var before = Save();
        var vanilla = new GiftInventory(unit);
        vanilla.LoadFromSaveData(Gifts(before, "Malkuth"));
        Program.Require(vanilla.GetGifts().Single().ClassInfo.id == 11 && !vanilla.GetEquippedList().Single().isShowEquipGift &&
            inventory.GetEquippedList().Count == 2 && before.GetData("customStorage").GetDictionarySelf().Count == 1,
            "Native projection exposed symbols, broke hidden flags or changed the live equipment.");
        var copy = new GiftInventory(unit);
        copy.LoadFromSaveData(inventory.GetSaveData());
        Program.Require(copy.AlreadyGained(spare.Info) && copy.GetEquippedList().Count == 2, "Direct sparring copy lost symbols.");
        var archive = SymbolArchive.Read(folder, Revision(before));
        Program.Require(archive.Units[("Malkuth", 1)].Count == 3 && Revision(Save()) == Revision(before),
            "Missing acquired symbols or unstable revision.");

        // A missing provider's data is retained on the original librarian over a cross-floor swap.
        Persistence.Apply(vanilla, archive.Units[("Malkuth", 1)], id => id == eye.Id ? null : Catalog.Find(id));
        unit.giftInventory = vanilla;
        SaveData after = null;
        Program.Require(LibrarianSwap.Exchange(first, 1, second, 1, () => (after = Save()) != null) &&
            Revision(after) != Revision(before), "A swap failed to commit a separate roster revision.");
        Persistence.Load(after, folder);
        var restored = new GiftInventory(unit);
        restored.LoadFromSaveData(Gifts(after, "Yesod"));
        Program.Require(restored.GetGifts().Count == 4 && restored.GetUnequippedList().Any(g => g.ClassInfo == spare.Info) &&
            restored.GetEquippedList().Any(g => g.ClassInfo == mask.Info && g.isShowEquipGift) &&
            restored.GetEquippedList().Any(g => g.ClassInfo == eye.Info && !g.isShowEquipGift) &&
            Gifts(after, "Malkuth").GetData("equipList").GetListCount() == 0,
            "Restoring the provider or swapping floors lost IDs, visibility or original ownership.");
        Persistence.Load(before, folder);
        var backup = new GiftInventory(unit);
        backup.LoadFromSaveData(Gifts(before, "Malkuth"));
        Program.Require(backup.GetGifts().Count == 4, "A later save overwrote a previous slot or backup.");
        File.Delete(Path.Combine(folder, Revision(before) + ".xml"));
        bool missing = false;
        try { Persistence.Load(RoundTrip(before), folder); }
        catch (FileNotFoundException) { missing = true; }
        Program.Require(missing && !Persistence.Readable && Revision(Save()) == Revision(before),
            "An unreadable save lost the original external reference.");
    }
}
