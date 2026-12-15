using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BEPFTU.Base;
using BEPPageAppend;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;

internal static class CoreFusionProtectionChecks
{
    private static BookInventoryModel Inventory => Singleton<BookInventoryModel>.Instance;

    internal static void Run()
    {
        var harmony = new Harmony("bep.fairytechutil.tests.core-fusion-protection");
        var previous = new Dictionary<FieldInfo, object>();
        var log = CreationDiagnostic.Write;
        try
        {
            CreationDiagnostic.Write = _ => { }; // Simulated failed save, no Unity logger.
            foreach (var type in new[] { typeof(BookInventoryModel), typeof(BookXmlList), typeof(PassiveXmlList),
                typeof(CustomCoreBookInventoryModel), typeof(InventoryModel), typeof(SaveManager), typeof(ItemXmlDataList) })
            {
                var field = AccessTools.Field(type == typeof(ItemXmlDataList) ? type : typeof(Singleton<>).MakeGenericType(type), "_instance");
                previous.Add(field, field.GetValue(null));
                field.SetValue(null, Activator.CreateInstance(type));
            }
            foreach (var patch in typeof(CoreFusionPersistence).GetNestedTypes(BindingFlags.NonPublic))
                if (patch.IsDefined(typeof(HarmonyPatch), false)) harmony.CreateClassProcessor(patch).Patch();
            harmony.CreateClassProcessor(AccessTools.Inner(typeof(CoreFusionStore), "FusedName")).Patch();
            Check();
        }
        finally
        {
            CreationDiagnostic.Write = log;
            CoreFusionPersistence.Reset();
            harmony.UnpatchSelf();
            foreach (var pair in previous) pair.Key.SetValue(null, pair.Value);
        }
        Console.WriteLine("PASS broken key-page fusions, provider recovery, surviving ingredients and missing rows.");
    }

    private static SaveData Save(out SaveData pairs)
    {
        var root = new SaveData();
        root.AddData("bookInventory", Inventory.GetSaveData());
        var manager = Singleton<SaveManager>.Instance;
        var table = (Dictionary<string, int>)AccessTools.Field(typeof(SaveManager), "_packageIdTable").GetValue(manager);
        var ids = new SaveData();
        foreach (var pair in table) ids.AddData(pair.Key, new SaveData(pair.Value));
        root.AddData("packageIdTable", ids);
        AccessTools.Field(typeof(SaveManager), "_packageIdTableReverse").SetValue(manager, table.ToDictionary(p => p.Value, p => p.Key));
        pairs = CoreFusionPersistence.Extract(root);
        Program.Require(pairs.GetListCount() == 1, "A fusion was lost while saving.");
        return root;
    }

    private static void Restore(SaveData root, SaveData pairs, params BookXmlInfo[] available)
    {
        var definitions = available.ToList();
        definitions.Add(new BookXmlInfo { _id = 102 }); // Native inventory always restores the Black Silence.
        Singleton<BookXmlList>.Instance.Init(definitions);
        CoreFusionPersistence.Restore(root, pairs);
        // The console runner cannot select a character skin through Unity's RNG.
        var replacements = (Dictionary<SaveData, BookXmlInfo>)AccessTools.Field(typeof(CoreFusionPersistence), "replacements").GetValue(null);
        foreach (var item in replacements.Values)
        {
            item.CharacterSkin.Clear();
            CoreFusionStore.OriginalBook(item).CharacterSkin.Clear();
        }
        Inventory.LoadFromSaveData(root.GetData("bookInventory"));
    }

    private static BookModel Load(SaveData root, SaveData pairs, params BookXmlInfo[] available)
    {
        Restore(root, pairs, available);
        Program.Require(Singleton<SaveManager>.Instance.errorLog.Count == 0 && Inventory.GetBookList_equip().Count == 1 &&
            PageInscriptionApi.GetReservedKeyPageMaterials().Length == 1, "Native load rejected or released a fusion ingredient.");
        return Inventory.GetBookList_equip().Single();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Check()
    {
        var basis = new BookXmlInfo { workshopID = "fusion.basis", _id = 11, EquipEffect = { Hp = 40, Break = 30 } };
        var donor = new BookXmlInfo { workshopID = "fusion.donor", _id = 11, EquipEffect = { Hp = 60, Break = 40 } };
        var passive = new PassiveXmlInfo { workshopID = "fusion.dependency", _id = 61 };
        var empty = new PassiveXmlInfo { _id = 9999999 };
        donor.EquipEffect.PassiveList.Add(passive.id);
        var card = new DiceCardXmlInfo(new LorId(200011));
        ItemXmlDataList.instance.InitCardInfo(new List<DiceCardXmlInfo> { card });
        Singleton<PassiveXmlList>.Instance.Init(new List<PassiveXmlInfo> { empty, passive });
        Singleton<InventoryModel>.Instance.Init();
        Inventory.Init();
        var first = Inventory.CreateBook(basis);
        var second = Inventory.CreateBook(donor);
        second.GetDeckAll_nocopy()[3].GetCardList_nocopy().Add(card);
        Program.Require(CoreFusionStore.TryCreateNamed(first, second, -1, new[] { passive.id }, null, "Original fusion", out var error, () => true),
            "Cannot create the test fusion. " + error);
        string identity = PageInscriptionApi.GetKeyPageFusionId(first);
        var initial = Save(out var pairs);
        var broken = Load(initial, pairs, basis);
        Program.Require(identity != null && PageInscriptionApi.GetKeyPageFusionId(broken) == identity &&
            PageProtection.IsBroken(broken.ClassInfo) && broken.ClassInfo.canNotEquip && broken.GetName() == broken.ClassInfo.InnerName,
            "The broken fusion lost its identity or kept its original name.");
        var saved = Save(out var savedPairs);
        Singleton<PassiveXmlList>.Instance.Init(new List<PassiveXmlInfo> { empty });
        broken = Load(saved, savedPairs, basis, donor);
        Program.Require(PageProtection.IsBroken(broken.ClassInfo), "A missing selected passive left a partially active fusion.");
        saved = Save(out savedPairs);
        Singleton<PassiveXmlList>.Instance.Init(new List<PassiveXmlInfo> { empty, passive });
        var restored = Load(saved, savedPairs, basis, donor);
        Program.Require(PageInscriptionApi.GetKeyPageFusionId(restored) == identity && restored.GetName() == "Original fusion" &&
            restored.HP == 50 && restored.equipeffect.PassiveList.Single() == passive.id &&
            PageInscriptionApi.GetReservedKeyPageMaterials().Single().GetDeckAll_nocopy()[3]
                .GetCardList_nocopy().Single().id == card.id, "Restoring the provider lost the fusion stats, name or donor deck.");

        broken = Load(saved, savedPairs, basis);
        Program.Require(!CoreFusionStore.TryDismantle(broken, out error, () => false) &&
            PageInscriptionApi.GetKeyPageFusionId(broken) == identity && Inventory.GetBookCount(donor.id) == 1 &&
            CreatedPageInventory.Count(CreatedPageInventory.Stock(Singleton<InventoryModel>.Instance), card.id) == 0,
            "A failed dismantle changed book ownership or returned cards twice.");
        Program.Require(CoreFusionStore.TryDismantle(broken, out error, () => true) &&
            Inventory.GetBookList_equip().Single().ClassInfo == basis && broken.HP == 40 && Inventory.GetBookCount(donor.id) == 0 &&
            CreatedPageInventory.Count(CreatedPageInventory.Stock(Singleton<InventoryModel>.Instance), card.id) == 1,
            "Dismantling a missing donor lost the base or a deck card, or duplicated the donor. " + error);
        broken = Load(saved, savedPairs, donor);
        Program.Require(!CoreFusionStore.TryDismantle(broken, out error, () => false) &&
            PageInscriptionApi.GetKeyPageFusionId(broken) == identity && Inventory.GetBookCount(basis.id) == 1 &&
            Inventory.GetBookList_equip().Single() == broken, "A failed dismantle removed the missing base permanently.");
        Program.Require(CoreFusionStore.TryDismantle(broken, out error, () => true) &&
            Inventory.GetBookList_equip().Single().ClassInfo == donor && Inventory.GetBookCount(basis.id) == 0,
            "Dismantling a missing base lost the donor. " + error);

        var protectedDonor = PageProtection.BrokenBook(donor.id);
        broken = Load(saved, savedPairs, basis, protectedDonor);
        Program.Require(PageProtection.IsBroken(broken.ClassInfo) && CoreFusionStore.TryDismantle(broken, out error, () => true) &&
            Inventory.GetBookList_equip().Count == 2 && Inventory.GetBookByInstanceId(second.instanceId).ClassInfo == protectedDonor,
            "An exploration placeholder was discarded during dismantling. " + error);

        var inventory = saved.GetData("bookInventory");
        var rows = new SaveData(SaveDataType.List);
        var donorOnly = new SaveData(SaveDataType.List);
        foreach (SaveData row in inventory.GetData("bookList"))
            if (row.GetInt("instanceId") == first.instanceId) rows.AddToList(row);
            else donorOnly.AddToList(row);
        inventory.GetDictionarySelf()["bookList"] = rows;
        broken = Load(saved, savedPairs, basis, donor);
        var next = Save(out _);
        Program.Require(PageProtection.IsBroken(broken.ClassInfo) && next.GetData("bookInventory").GetData("bookList").GetListCount() == 1 &&
            CoreFusionStore.TryDismantle(broken, out error, () => true) && Inventory.GetBookList_equip().Single().ClassInfo == basis,
            "A missing physical row was reissued as a new owned book. " + error);

        // The donor was reassigned while the feature was disabled. A failed
        // reservation must not leave a synthetic base in the native inventory.
        inventory.GetDictionarySelf()["bookList"] = donorOnly;
        foreach (SaveData row in donorOnly) row.GetDictionarySelf()["equipedpassivebookinstanceid"] = new SaveData(43);
        Restore(saved, savedPairs, basis, donor);
        Program.Require(CoreFusionStore.Recipes.Count == 0 && Inventory.GetBookList_equip().Single().ClassInfo == donor &&
            Inventory.GetBookCount(basis.id) == 0, "A failed donor reservation granted an unowned base.");
    }
}
