using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BEPFTU.CustomBattleSymbol;
using HarmonyLib;

internal static class SymbolAttributionChecks
{
    private static GiftModel Symbol(GiftInventory inventory, int id, GiftPosition position, int bonus)
    {
        var symbol = new SymbolDefinition { Id = new LorId("symbol.budget.test", id),
            Info = new GiftXmlInfo { Position = position }, PassiveCost = bonus };
        Program.Require(Catalog.Register(symbol), "Test symbol registration failed.");
        var model = new GiftModel(symbol.Info);
        Program.Require(inventory.AddGift(model), "Test symbol acquisition failed.");
        return model;
    }

    internal static void Run()
    {
        var harmony = new Harmony("bep.fairytechutil.symbol.attribution.tests");
        var library = LibraryModel.Instance;
        var chapter = AccessTools.Field(typeof(LibraryModel), "_currentChapter");
        int previous = library.GetChapter();
        var services = typeof(BEPFTU.Base.Features).Assembly.GetType("BEPFTU.Base.BattleSymbolServices", true);
        var bonus = AccessTools.Property(services, "SymbolBonus");
        var required = AccessTools.Property(services, "ExtendedBonusRequired");
        var oldBonus = bonus.GetValue(null);
        var oldRequired = required.GetValue(null);
        try
        {
            // UI methods contain Unity engine calls that the console runner cannot JIT.
            foreach (var patch in new[] { "NativeLimit", "Equip", "Remove", "RemoveAll" })
                harmony.CreateClassProcessor(AccessTools.Inner(typeof(Attribution), patch)).Patch();
            Attribution.Install();
            chapter.SetValue(library, 7);
            CheckBudgets(required);
        }
        finally
        {
            chapter.SetValue(library, previous);
            bonus.SetValue(null, oldBonus);
            required.SetValue(null, oldRequired);
            harmony.UnpatchSelf();
        }
        Console.WriteLine("PASS battle symbol attribution budgets, same-slot replacement and blocked removal.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckBudgets(PropertyInfo required)
    {
        var unit = (UnitDataModel)FormatterServices.GetUninitializedObject(typeof(UnitDataModel));
        var inventory = unit.giftInventory = new GiftInventory(unit);
        var basic = new BookModel();
        basic.SetBasicBookOwner(unit);
        var worn = new BookModel();
        worn.SetOwner(unit);
        AccessTools.Field(typeof(UnitDataModel), "_defaultBook").SetValue(unit, basic);
        AccessTools.Field(typeof(UnitDataModel), "_bookItem").SetValue(unit, worn);
        var two = Symbol(inventory, 1, GiftPosition.Eye, 2);
        var one = Symbol(inventory, 2, GiftPosition.Nose, 1);
        var replacement = Symbol(inventory, 3, GiftPosition.Eye, 2);
        var vanilla = new GiftModel(new GiftXmlInfo { id = 42, Position = GiftPosition.Eye });
        Program.Require(inventory.AddGift(vanilla) && inventory.Equip(two) && inventory.Equip(one) &&
            worn.GetMaxPassiveCost() == 15 && basic.GetMaxPassiveCost() == 15 && new BookModel().GetMaxPassiveCost() == 12,
            "Attribution bonuses must stack for the wearer only.");

        var native = new PassiveXmlInfo { _id = 1001, cost = 14 };
        worn.GetPassiveModelList().Add(new PassiveModel { originData = new PassiveModel.PassiveModelSavedData(native, 1, 2) });
        Program.Require(!inventory.UnEquip(two) && !inventory.Equip(vanilla) && inventory.Equip(replacement) &&
            !Attribution.CanChangeBook(unit, null), "Normal attribution removal/replacement guard failed.");
        inventory.UnEquipAll();
        Program.Require(inventory.GetEquippedList().Count == 2 && inventory.UnEquip(one) && worn.GetMaxPassiveCost() == 14,
            "A rejected bulk removal must be atomic. Exact-limit assignments remain valid.");

        // Exercise the optional PageAppend DLL through its real draft and assignment store.
        var module = Assembly.Load("BEPFTU.PageAppend");
        var extension = module.GetType("BEPPageAppend.ExtendedAttribution", true);
        var type = module.GetType("BEPPageAppend.AttributionDraft", true);
        var draft = AccessTools.Constructor(type, new[] { typeof(BookModel) }).Invoke(new object[] { worn });
        var donor = new BookModel();
        var extra = new PassiveXmlInfo { _id = 1002, cost = 15 };
        donor.GetPassiveModelList().Add(new PassiveModel { originpassive = extra });
        ((List<BookModel>)AccessTools.Field(type, "Donors").GetValue(draft)).Add(donor);
        ((IDictionary)AccessTools.Field(type, "selected").GetValue(draft)).Add(donor, new List<PassiveXmlInfo>());
        bool Select() => (bool)AccessTools.Method(type, "Select").Invoke(draft, new object[] { donor, extra.id });
        Program.Require(!Select(), "Extended attribution exceeded the effective cap.");
        extra.cost = 14;
        Program.Require(Select(), "Each budget should receive its own full bonus.");
        native.cost = 12;
        required.SetValue(null, Delegate.CreateDelegate(typeof(Func<BookModel, int>), AccessTools.Method(extension, "BonusRequired")));
        var assigned = (IDictionary)AccessTools.Field(extension, "Assigned").GetValue(null);
        assigned.Add(worn, draft);
        try
        {
            Program.Require(!inventory.UnEquip(replacement) && !inventory.Equip(vanilla) &&
                !Attribution.CanChangeBook(unit, null), "Extended assignment allowed losing a required symbol.");
            extra.cost = 12;
            basic.GetPassiveModelList().Add(new PassiveModel
            {
                originData = new PassiveModel.PassiveModelSavedData(new PassiveXmlInfo { cost = 13 }, 0, 3)
            });
            Program.Require(!inventory.UnEquip(replacement), "Inactive default Key Page lost its required symbol.");
            basic.GetPassiveModelList().Clear();
            Program.Require(inventory.Equip(vanilla) && worn.GetMaxPassiveCost() == 12 &&
                Attribution.CanChangeBook(unit, null), "Reducing both costs must unlock equipment changes.");
        }
        finally { assigned.Remove(worn); }
    }
}
