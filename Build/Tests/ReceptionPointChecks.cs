using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using LOR_DiceSystem;

internal static class ReceptionPointChecks
{
    internal static void Run()
    {
        var shop = Assembly.Load("BEPFTU.Shop");
        var rewards = shop.GetType("BEPLibraryShop.ReceptionPoints", true);
        var economy = shop.GetType("BEPLibraryShop.ShopEconomy", true);
        var current = AccessTools.Field(shop.GetType("BEPLibraryShop.ShopSave", true), "Current");
        var notice = AccessTools.Property(shop.GetType("BEPLibraryShop.ShopSettings", true), "NotifyReceptionPoints");
        var oldNotice = notice.GetValue(null);
        var previous = new Dictionary<FieldInfo, object>();
        void Replace(FieldInfo field, object value)
        {
            previous.Add(field, field.GetValue(null));
            field.SetValue(null, value);
        }
        int Balance() => (int)AccessTools.Property(economy, "Balance").GetValue(null);
        var controller = (StageController)FormatterServices.GetUninitializedObject(typeof(StageController));
        StageModel Begin()
        {
            var stage = new StageModel();
            AccessTools.Field(typeof(StageModel), "_classInfo").SetValue(stage,
                new StageClassInfo { workshopID = "test.invitation", _id = 1, stageType = StageType.Invitation });
            AccessTools.Field(typeof(StageController), "_stageModel").SetValue(controller, stage);
            return stage;
        }
        void Record(BattleUnitModel actor) => AccessTools.Method(AccessTools.Inner(rewards, "RecordDefeat"), "Postfix")
            .Invoke(null, new object[] { actor });
        void Win(StageModel stage) => AccessTools.Method(AccessTools.Inner(rewards, "Victory"), "Postfix")
            .Invoke(null, new object[] { stage });
        var lines = new List<string>();
        bool Notify(bool original) => (bool)AccessTools.Method(rewards, "AppendNotification")
            .Invoke(null, new object[] { original, lines });
        try
        {
            Replace(current, Activator.CreateInstance(current.FieldType, true));
            Replace(AccessTools.Field(economy, "session"), null);
            Replace(AccessTools.Field(typeof(Singleton<StageController>), "_instance"), controller);
            AccessTools.Field(typeof(StageController), "_stageType").SetValue(controller, StageType.Invitation);
            Replace(AccessTools.Field(typeof(TextDataModel), "_isLoaded"), true);
            Replace(AccessTools.Field(typeof(TextDataModel), "_dic"), new Dictionary<string, string>
                { ["bep.libraryshop.PointsReceived"] = "{0} PP" });

            Begin();
            Record(Guest());
            Program.Require(Balance() == 0 && !Notify(false), "A kill paid out before a reception victory.");
            var raid = Begin();
            raid.SetStageStorgeData("bep.fairytechutil.raid", true);
            Record(Guest());
            Win(raid);
            Program.Require(Balance() == 0, "A raid paid regular invitation PP.");

            var first = Begin();
            var enemy = Guest();
            Record(enemy);
            Record(enemy);
            Record(Guest(Faction.Player));
            var revived = Guest();
            Record(revived);
            revived.UnitData.isDead = false;
            Win(first);
            Win(first);
            Program.Require(Balance() == 230 && !Notify(false) && Notify(true) && lines.Count == 0,
                "Incorrect credit, leaked reception progress or an unexpected default notification.");

            notice.SetValue(null, true);
            var second = Begin();
            Record(Guest());
            Record(Guest());
            Win(second);
            lines.Add("Book");
            Program.Require(Balance() == 690 && Notify(true) && lines.Count == 2 && lines[0] == "Book" &&
                lines[1] == "460 PP" && !Notify(false), "Missing, duplicated or overwritten reception notification.");
            AccessTools.Field(current.FieldType, "Points").SetValue(current.GetValue(null), int.MaxValue - 3);
            var capped = Begin();
            Record(Guest());
            Win(capped);
            Program.Require(Balance() == int.MaxValue && Notify(false) && lines[2] == "3 PP",
                "PP overflowed or the notification exceeded the actual credit.");
        }
        finally
        {
            notice.SetValue(null, oldNotice);
            foreach (var pair in previous) pair.Key.SetValue(null, pair.Value);
        }
        Console.WriteLine("PASS regular reception PP, duplicate guests, victory scope, cap and combined notifications.");
    }

    // 3 * (40 + 20) + two Urban Nightmare Limited copies + one Urban Legend Limited.
    private static BattleUnitModel Guest(Faction faction = Faction.Enemy)
    {
        var deck = new DeckModel();
        var page = new DiceCardXmlInfo(new LorId(1)) { Chapter = 5, Rarity = Rarity.Rare };
        deck.GetCardList_nocopy().AddRange(new[] { page, page,
            new DiceCardXmlInfo(new LorId(2)) { Chapter = 3, Rarity = Rarity.Rare } });
        var book = (BookModel)FormatterServices.GetUninitializedObject(typeof(BookModel));
        AccessTools.Field(typeof(BookModel), "_maxHp").SetValue(book, 40);
        AccessTools.Field(typeof(BookModel), "_maxBp").SetValue(book, 20);
        AccessTools.Field(typeof(BookModel), "_classInfo").SetValue(book, new BookXmlInfo());
        AccessTools.Field(typeof(BookModel), "_deck").SetValue(book, deck);
        var data = (UnitDataModel)FormatterServices.GetUninitializedObject(typeof(UnitDataModel));
        data.giftInventory = new GiftInventory(data);
        AccessTools.Field(typeof(UnitDataModel), "_bookItem").SetValue(data, book);
        var unit = (UnitBattleDataModel)FormatterServices.GetUninitializedObject(typeof(UnitBattleDataModel));
        unit.unitData = data;
        unit.isDead = unit.enterTheBattle = true;
        var actor = new BattleUnitModel(0) { faction = faction };
        AccessTools.Field(typeof(BattleUnitModel), "_unitData").SetValue(actor, unit);
        return actor;
    }
}
