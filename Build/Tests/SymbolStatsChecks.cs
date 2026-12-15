using System;
using System.Reflection;
using System.Runtime.Serialization;
using BEPFTU.CustomBattleSymbol;
using HarmonyLib;
using LOR_DiceSystem;

internal static class SymbolStatsChecks
{
    internal static void Run()
    {
        var patches = new Harmony("bep.fairytechutil.tests.symbolstats");
        try
        {
            // UI rendering needs the running game. Only patch the native model in the desktop CLR.
            foreach (var type in typeof(SymbolStats).GetNestedTypes(BindingFlags.NonPublic))
                if (type.IsDefined(typeof(HarmonyPatch), false)) patches.CreateClassProcessor(type).Patch();
            CheckWearer();
        }
        finally { patches.UnpatchSelf(); }
        Console.WriteLine("PASS equipped battle symbol stats, stacking, resistance grades, opening resources and removal.");
    }

    private static GiftModel Equip(GiftInventory inventory, SymbolDefinition definition)
    {
        var gift = new GiftModel(definition.Info);
        Program.Require(Catalog.Register(definition) && inventory.AddGift(gift) && inventory.Equip(gift),
            "Failed to register and equip a test symbol.");
        return gift;
    }

    // Invoke tiny native getters through reflection to avoid the desktop JIT
    // inlining them before Harmony installs the test patches.
    private static int Stat(BookModel book, string name) =>
        (int)AccessTools.Method(typeof(BookModel), name).Invoke(book, null);

    private sealed class Penalty : BattleUnitBuf
    {
        public override int SpeedDiceNumAdder() => -2;
        public override int MaxPlayPointAdder() => -2;
    }

    private static void CheckWearer()
    {
        var owner = (UnitDataModel)FormatterServices.GetUninitializedObject(typeof(UnitDataModel));
        var inventory = owner.giftInventory = new GiftInventory(owner);
        var xml = new BookXmlInfo { _id = 200010,
            EquipEffect = new BookEquipEffect { Hp = 58, Break = 27, SpeedMin = 2, Speed = 6, AddedStartDraw = 1 } };
        var book = new BookModel(xml);
        book.SetOwner(owner);
        AccessTools.Field(typeof(UnitDataModel), "_bookItem").SetValue(owner, book);
        var otherCopy = new BookModel(xml);
        otherCopy.SetBasicBookOwner(owner);

        var first = Equip(inventory, new SymbolDefinition
        {
            Id = new LorId("symbols.stats", 1), Info = new GiftXmlInfo { Position = GiftPosition.Mask,
                Stat = new GiftStatEffect { Hp = 7, Break = 3 } },
            Speed = 2, SpeedDice = 1, StartHand = 1, StartLight = 1, MaxLight = 2,
            SResist = 1, PBResist = -1, HResist = 5, HBResist = -5
        });
        first.isShowEquipGift = false;
        Program.Require(owner.MaxHp == 65 && owner.Break == 30 && book.HP == 58 && book.Break == 27,
            "Gift health and stagger must be applied once and leave book values intact.");
        Program.Require(Stat(book, "get_SpeedMin") == 4 && Stat(book, "get_SpeedMax") == 8 &&
            Stat(book, "get_SpeedDiceNum") == 2 && Stat(book, "GetStartDraw") == 5 &&
            Stat(book, "GetStartPlayPoint") == 4 && Stat(book, "GetMaxPlayPoint") == 5,
            "Equipped symbol bonuses did not reach speed, hand and Light.");
        Program.Require(book.GetResistHP(BehaviourDetail.Slash) == AtkResist.Endure &&
            book.GetResistBP(BehaviourDetail.Slash) == AtkResist.Normal &&
            book.GetResistHP(BehaviourDetail.Penetrate) == AtkResist.Normal &&
            book.GetResistBP(BehaviourDetail.Penetrate) == AtkResist.Vulnerable &&
            book.GetResistHP(BehaviourDetail.Hit) == AtkResist.Immune &&
            book.GetResistBP(BehaviourDetail.Hit) == AtkResist.Weak &&
            book.GetResistHP(BehaviourDetail.None) == AtkResist.None, "Resistance grades changed the wrong damage channels.");
        Program.Require(Stat(otherCopy, "get_SpeedMin") == 2 && otherCopy.GetResistHP(BehaviourDetail.Slash) == AtkResist.Normal,
            "An inactive default or another copy inherited the wearer's equipment.");

        var battler = new BattleUnitModel(0);
        var battle = new UnitBattleDataModel(new StageModel(), owner);
        battle.emotionDetail.SetUnit(battler);
        battler.equipment.SetUnitData(owner);
        AccessTools.Field(typeof(BattleUnitModel), "_unitData").SetValue(battler, battle);
        var rule = book.GetSpeedDiceRule(battler);
        Program.Require(rule.diceNum == 2 && rule.diceMin == 4 && rule.diceFaces == 8 &&
            owner.GetStartDraw() == 5 && battler.cardSlotDetail.GetStartingPlayPoint() == 4 &&
            battler.cardSlotDetail.GetMaxPlayPoint() == 5, "Battle setup did not receive symbol stats.");
        battler.breakDetail.breakLife = 1;
        Program.Require(battler.GetResistHP(BehaviourDetail.Slash) == AtkResist.Endure &&
            battler.GetResistBP(BehaviourDetail.Penetrate) == AtkResist.Vulnerable, "Battle damage ignored resistance modifiers.");
        battler.breakDetail.breakLife = 0;
        Program.Require(battler.GetResistHP(BehaviourDetail.Slash) == AtkResist.Weak,
            "Symbol bonuses must not bypass the native stagger penalty.");

        var second = Equip(inventory, new SymbolDefinition
        {
            Id = new LorId("symbols.stats", 2), Info = new GiftXmlInfo { Position = GiftPosition.Hood,
                Stat = new GiftStatEffect { Hp = -9999, Break = -9999 } },
            Speed = -99, SpeedDice = 9, StartHand = -9, StartLight = 12, MaxLight = 12,
            SResist = -1, PBResist = 2
        });
        Program.Require(owner.StartHp == 1 && owner.Break == 1 && Stat(book, "get_SpeedMin") == 1 &&
            Stat(book, "get_SpeedMax") == 1 && Stat(book, "get_SpeedDiceNum") == 10 &&
            Stat(book, "GetStartDraw") == 0 && Stat(book, "GetStartPlayPoint") == 13 &&
            Stat(book, "GetMaxPlayPoint") == 13 && book.GetResistHP(BehaviourDetail.Slash) == AtkResist.Normal &&
            book.GetResistBP(BehaviourDetail.Penetrate) == AtkResist.Endure,
            "Modifiers from multiple symbols must be added before bounding the total.");
        AccessTools.Field(typeof(BattleUnitEmotionDetail), "_emotionLevel").SetValue(battle.emotionDetail, 4);
        rule = book.GetSpeedDiceRule(battler);
        Program.Require(rule.diceNum == 11 && rule.speedDiceList.Count == 11 && battler.MaxPlayPoint == 17,
            "Emotion level increases must still apply after the symbol-adjusted base stats.");
        Program.Require(inventory.UnEquip(first) && inventory.UnEquip(second) &&
            owner.MaxHp == 58 && owner.Break == 27 && Stat(book, "get_SpeedMin") == 2 &&
            Stat(book, "get_SpeedDiceNum") == 1 && Stat(book, "GetStartDraw") == 4 &&
            Stat(book, "GetMaxPlayPoint") == 3 && book.GetResistBP(BehaviourDetail.Hit) == AtkResist.Normal,
            "Removing symbols did not restore the original stats.");
        var penalty = Equip(inventory, new SymbolDefinition
        {
            Id = new LorId("symbols.stats", 3), Info = new GiftXmlInfo { Position = GiftPosition.Hood,
                Stat = new GiftStatEffect() },
            SpeedDice = -9, MaxLight = -12
        });
        AccessTools.Field(typeof(BattleUnitEmotionDetail), "_emotionLevel").SetValue(battle.emotionDetail, 0);
        battler.bufListDetail.GetActivatedBufList().Add(new Penalty());
        rule = book.GetSpeedDiceRule(battler);
        Program.Require(Stat(book, "get_SpeedDiceNum") == 1 && Stat(book, "GetMaxPlayPoint") == 1 &&
            rule.diceNum == 0 && rule.speedDiceList.Count == 0 && battler.MaxPlayPoint == 0 && inventory.UnEquip(penalty),
            "Battle penalties combined with symbols must never produce negative slot or Light counts.");
        AccessTools.Field(typeof(UnitDataModel), "_bookItem").SetValue(owner, null);
        AccessTools.Field(typeof(UnitDataModel), "_defaultBook").SetValue(owner, otherCopy);
        Program.Require(inventory.Equip(first) && Stat(otherCopy, "get_SpeedMin") == 4 && Stat(book, "get_SpeedMin") == 2,
            "Gifts did not follow the librarian onto their default page.");
    }
}
