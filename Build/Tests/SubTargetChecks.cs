using System;
using System.Collections.Generic;
using System.Xml;
using BEPFTU.SubTargetSelect;
using BEPKeywordSet;
using HarmonyLib;
using LOR_DiceSystem;
using Target = BattlePlayingCardDataInUnitModel.SubTarget;

internal static class SubTargetChecks
{
    private static BattleUnitModel Unit(int id)
    {
        var unit = new BattleUnitModel(id) {
            faction = id == 0 ? Faction.Player : Faction.Enemy,
            cardOrder = 0, speedDiceResult = new List<SpeedDice> { new SpeedDice(), new SpeedDice() }
        };
        unit.cardSlotDetail.InitCardSlots(2);
        return unit;
    }

    internal static void Run()
    {
        var actor = Unit(0);
        var main = Unit(1);
        var first = Unit(2);
        var second = Unit(3);
        var third = Unit(4);
        var all = BattleObjectManager.instance.GetList();
        var xml = new DiceCardXmlInfo(new LorId("test.subtargets", 1));
        var card = BattleDiceCardModel.CreatePlayingCard(xml);
        var action = new BattlePlayingCardDataInUnitModel { owner = actor, target = main, card = card };
        void Pick(BattleUnitModel unit, int slot) => Selection.Toggle(actor, card, unit, slot, Selection.Limit(card));
        try
        {
            foreach (var range in new[] { CardRange.FarArea, CardRange.FarAreaEach })
            {
                card.GetSpec().Ranged = range;
                var kept = new Target { target = first, targetSlotOrder = 1 };
                var changed = new Target { target = second };
                action.subTargets.AddRange(new[] { kept, changed });
                Pick(main, 1);
                Pick(first, 0);
                Pick(first, 0);
                Pick(second, 0);
                Pick(second, 1);
                Pick(third, 1);
                action.slotOrder = 1;
                Program.Require(!Selection.Apply(action), "Applied a preference to the wrong source die.");
                action.slotOrder = 0;
                Program.Require(Selection.Apply(action) && action.subTargets.Count == 2 &&
                    changed.targetSlotOrder == 1 && kept.targetSlotOrder == 1 && action.targetSlotOrder == 0 &&
                    Selection.Picks.Count == 1 && Selection.Picks[0].target == second,
                    "Mass assignment must preserve native membership, main die and unmarked dice.");
                Selection.Clear();
                Pick(second, 0);
                second.speedDiceResult[0].isControlable = false;
                Program.Require(!Selection.Apply(action) && changed.targetSlotOrder == 1 &&
                    !Selection.CanSelect(first, -1) && !Selection.CanSelect(first, 2), "Invalid secondary die accepted.");
                second.speedDiceResult[0].isControlable = true;
                Selection.Clear();
                action.subTargets.Clear();
            }

            card.GetSpec().Ranged = CardRange.Near;
            Program.Require(Selection.Limit(card) == 0, "Ordinary page captured Shift.");
            var doc = new XmlDocument();
            doc.LoadXml("<Card><GroupCombat Count='2'/></Card>");
            AccessTools.Method(typeof(Page_Keywords), "ReadPage").Invoke(null, new object[] { doc.DocumentElement, card.GetID() });
            AccessTools.Method(typeof(KeywordSet_Initializer), "RegisterHooks").Invoke(null, null);
            var group = typeof(Page_Keywords).Assembly.GetType("BEPKeywordSet.GroupCombat_Targets", true);
            List<Target> Read() => (List<Target>)AccessTools.Method(group, "GetTargets").Invoke(null, new object[] { action });
            all.Add(main);
            all.Add(first);
            all.Add(second);
            all.Add(third);
            Program.Require(Selection.Limit(card) == 2, "Missing Group Combat limit.");
            Pick(first, 1);
            Pick(second, 1);
            Pick(third, 1);
            Program.Require(Selection.Apply(action), "No Group Combat targets applied.");
            Selection.Clear();
            var chosen = Read();
            Program.Require(action.subTargets.Count == 0 && chosen.Count == 2 &&
                chosen.TrueForAll(t => t.targetSlotOrder == 1) && chosen[0].target == second && chosen[1].target == third,
                "Group Combat should retain the two most recent opponents independently of mass attacks.");
            card.GetSpec().Ranged = CardRange.Far;
            Pick(third, 1);
            Pick(main, 1);
            Selection.Apply(action);
            chosen = Read();
            Program.Require(chosen.Count == 2 && chosen[0].target == first && chosen[0].targetSlotOrder == 0 &&
                chosen[1].target == third && chosen[1].targetSlotOrder == 1, "Missing automatic Group Combat fallback.");
            card.GetSpec().affection = CardAffection.TeamNear;
            Program.Require(Selection.Limit(card) == 0, "TeamNear should keep its native behavior.");
        }
        finally
        {
            Selection.Clear();
            foreach (var unit in new[] { main, first, second, third }) all.Remove(unit);
        }
        Console.WriteLine("PASS mass and Group Combat secondary dice, replacement, cancellation, exclusions and automatic fallback.");
    }
}
