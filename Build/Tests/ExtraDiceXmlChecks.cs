using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using BEPFTU.Base;
using BEPKeywordSet;
using LOR_DiceSystem;
using UnityEngine;

// This type lives outside ExtraDice, like an effect supplied by another mod.
public sealed class BEPExtraDice_PackageProbe : BEPExtraDice_Base
{
    internal readonly List<(BattleDiceBehavior, int, bool)> Calls = new List<(BattleDiceBehavior, int, bool)>();
    internal int Modifier;
    public override void BeforeRollDice(BattleDiceBehavior die, int power)
    {
        Calls.Add((die, power, true));
        die.ApplyDiceStatBonus(new DiceStatBonus { power = power + Modifier });
    }
    public override void AfterRollDice(BattleDiceBehavior die, int power) => Calls.Add((die, power, false));
}

internal static class ExtraDiceXmlChecks
{
    internal static void Run()
    {
        var previous = DieDefinitions.Catalog;
        var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
        try
        {
            var warnings = new List<string>();
            var catalog = new DieCatalog(warnings.Add);
            DieDefinitions.Catalog = catalog;
            catalog.Load(ModPaths.ModRoot);
            Program.Require(warnings.Count == 0, string.Join(Environment.NewLine, warnings));
            CheckBuiltIns();

            var folder = directory.CreateSubdirectory("BEPFTU.ExtraDice");
            File.WriteAllText(Path.Combine(folder.FullName, "ExtraDice.xml"), @"<ExtraDice>
                <Die Id='BEPCoin' Effect='Void'/>
                <Die Id=' '/>
                <Die Id='BadColor' Color='#00zz00'/>
                <Die Id='BadAnimation' Animation='Unknown'/>
                <Die Id='BadType' Type='Attack'/>
                <Die Id='BadScript' Effect='NoSuchEffect'/>
                <Die Id='BadPower' Power='2147483648'/>
                <Die Id='Azure' Type='Def' Color='#1234AB' Glow='#ABCDFF' Animation='Sparkles' Effect='Linked'
                     Keywords='BEPLinkedDie, AzureDescription'/>
                <Die Id='BlueCoin' Type='Any' Color='#0000FF' Animation='Coin' Effect='Coin' Power='+7'/>
                <Die Id='CoinIcon' Animation='Coin' Color='#CC3333'/>
                <Die Id='PlainCoin' Animation='None' Effect='Coin' Power='5'/>
                <Die Id='Probe' Effect='PackageProbe' Power='-4'/>
            </ExtraDice>");
            catalog.Load(directory.FullName);
            Program.Require(warnings.Count == 7 &&
                new[] { "", "BadColor", "BadAnimation", "BadType", "BadScript", "BadPower" }.All(id => catalog.Find(id) == null) &&
                Coin_Die.IsCoin(Read("BEPExtraDice='BEPCoin'")),
                "Invalid or duplicate definitions were accepted, or a valid entry was skipped. " + string.Join(" / ", warnings));
            CheckCustomDice();
        }
        finally
        {
            DieDefinitions.Catalog = previous;
            directory.Delete(true);
        }
        Console.WriteLine("PASS ExtraDice XML, legacy attributes, custom styles and external roll callbacks.");
    }

    private static DiceBehaviour Read(string attributes, BehaviourType type = BehaviourType.Atk, Action<string> warn = null)
    {
        var doc = new XmlDocument();
        doc.LoadXml("<Behaviour " + attributes + "/>");
        var die = new DiceBehaviour { Type = type, Min = 3, Dice = 6 };
        DieDefinitions.ReadDie(doc.DocumentElement, die, "test page", warn ?? (message => throw new InvalidDataException(message)));
        return die;
    }

    private static void CheckBuiltIns()
    {
        void Check(string id, string old, Func<DiceBehaviour, bool> matches, string extra = "")
        {
            foreach (var attributes in new[] { "BEPExtraDice='" + id + "' " + extra, old })
            {
                var die = Read(attributes);
                var style = Coin_Die.IsCoin(die) ? DieDefinitions.CoinStyle(die) : DieDefinitions.Style(die);
                Program.Require(matches(die) && style != null && style == DieDefinitions.Catalog.Find(id).Style,
                    "Incorrect effect or style for " + attributes);
            }
        }

        Check("BEPRetained", "Retain='true'", Retained_Die.IsRetained);
        Check("BEPLinked", "Linked='true'", Linked_Die.IsLinked);
        Check("BEPGuaranteed", "Guaranteed='true'", Guaranteed_Die.IsGuaranteed);
        Check("BEPSubtractive", "Subtract='true'", Subtractive_Die.IsSubtractive);
        Check("BEPVoid", "Void='true'", d => Void_Die.IsVoid(d) && d.Min == 1 && d.Dice == 1);
        Check("BEPCoin", "Coin='-2'", d => Coin_Die.TryGet(d, out int n) && n == -2 && !Coin_Die.IsResonance(d),
            "BEPExtraDicePower='-2'");
        Check("BEPResonanceCoin", "Coin='+3' Resonance='true'",
            d => Coin_Die.TryGet(d, out int n) && n == 3 && Coin_Die.IsResonance(d), "BEPExtraDicePower='+3'");

        var mixed = Read("BEPExtraDice='BEPCoin' Void='true'");
        Program.Require(Coin_Die.TryGet(mixed, out int power) && power == 0 && !Void_Die.IsVoid(mixed),
            "A legacy attribute overrode the new ID or the default power.");
        foreach (var invalid in new[] { "BEPExtraDice='Missing'", "BEPExtraDice='BEPCoin' BEPExtraDicePower='x'", "Coin='x'" })
        {
            var warnings = new List<string>();
            var die = Read(invalid, warn: warnings.Add);
            Program.Require(warnings.Count > 0 && !Coin_Die.IsCoin(die) && DieDefinitions.Style(die) == null,
                "Invalid page attribute accepted without a warning: " + invalid);
        }
    }

    private static void CheckCustomDice()
    {
        var defense = Read("BEPExtraDice='Azure'", BehaviourType.Def);
        var style = DieDefinitions.Style(defense);
        Program.Require(Linked_Die.IsLinked(defense) && !Guaranteed_Die.IsGuaranteed(defense) &&
            style?.Animation == DieAnimation.Sparkles && style.Face == new Color32(0x12, 0x34, 0xAB, 255) &&
            style.Glow == new Color32(0xAB, 0xCD, 255, 255), "Custom color, animation or effect was ignored.");
        var keywords = new List<string> { "BEPLinkedDie" };
        DieDefinitions.AddKeywords(defense, keywords);
        Program.Require(keywords.SequenceEqual(new[] { "BEPLinkedDie", "AzureDescription" }), "Incorrect XML keywords.");
        var attack = Read("BEPExtraDice='Azure'", BehaviourType.Atk, _ => { });
        Program.Require(!Linked_Die.IsLinked(attack) && DieDefinitions.Style(attack) == null, "Type restriction ignored.");
        var coin = Read("BEPExtraDice='BlueCoin'");
        Program.Require(Coin_Die.TryGet(coin, out int power) && power == 7 && DieDefinitions.CoinStyle(coin)?.Face == Color.blue,
            "Custom coin lost its default power or face.");
        var visual = Read("BEPExtraDice='CoinIcon'");
        var plain = Read("BEPExtraDice='PlainCoin' BEPExtraDicePower='-1'");
        Program.Require(!Coin_Die.IsCoin(visual) && DieDefinitions.CoinStyle(visual)?.IconColor == Color.white &&
            Coin_Die.TryGet(plain, out power) && power == -1 && DieDefinitions.CoinStyle(plain) == null,
            "Coin animation and effect must be independent.");

        var probe = Read("BEPExtraDice='Probe'");
        probe.Min = probe.Dice = 1; // Use the deterministic roll installed by ExtraDiceChecks.
        var xml = new DiceCardXmlInfo(new LorId("test.extradice", 1));
        xml.DiceBehaviourList.Add(probe);
        var owner = new BattleUnitModel(1) { faction = Faction.Enemy };
        ExplorationBehaviorChecks.InitializeUnit(owner);
        var page = new BattlePlayingCardDataInUnitModel { card = BattleDiceCardModel.CreatePlayingCard(xml), owner = owner };
        page.ResetCardQueue();
        var copy = page.GetDiceBehaviorList().Single();
        var effect = (BEPExtraDice_PackageProbe)DieDefinitions.Catalog.Find("Probe").Effect;
        copy.BeforeRollDice(null);
        copy.RollDice();
        Program.Require(DiceUtilities.IsNonStandardDie(copy) && copy.PowerAdder == -4 &&
            effect.Calls.SequenceEqual(new[] { (copy, -4, true), (copy, -4, false) }),
            "A copied die lost its external effect, callback order or power.");
        effect.Modifier = 6;
        copy.BeforeRollDice(null);
        Program.Require(copy.PowerAdder == 2, "A reroll retained the previous bonus or discarded the new one.");
        DieDefinitions.Clear(copy.behaviourInCard);
        copy.BeforeRollDice(null);
        Program.Require(effect.Calls.Count == 3 && copy.PowerAdder == 0 && DieDefinitions.Style(probe) != null &&
            DieDefinitions.Style(copy.behaviourInCard) == null,
            "Clearing a copy kept its script or removed the original die's definition.");
    }
}
