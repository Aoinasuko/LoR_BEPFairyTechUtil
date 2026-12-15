using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using BEPFTU.CustomBattleSymbol;

public static class SymbolCatalogChecks
{
    internal static void Run(string package)
    {
        var document = new XmlDocument { XmlResolver = null };
        string folder = Path.Combine(package, "Examples", "CustomBattleSymbol");
        string directory = Path.Combine(folder, "BEPFTU.CustomBattleSymbol");
        document.Load(Path.Combine(directory, "Symbols.xml"));
        Program.Require(File.Exists(Path.Combine(folder, "Stargazer.cs.txt")), "Missing battle symbol script example.");
        var gifts = new List<GiftXmlInfo>
        {
            new GiftXmlInfo { id = 8, Position = GiftPosition.Eye, Resource = "eye" },
            new GiftXmlInfo { id = 10, Position = GiftPosition.Cheek, Resource = "cheek" },
            new GiftXmlInfo { id = 9, Position = GiftPosition.Ear, Resource = "ear" }
        };
        Type Resolve(string name) => typeof(SymbolCatalogChecks).Assembly.GetType(name);
        var entry = (XmlElement)document.SelectSingleNode("/BattleSymbols/Symbol[@id='1']");
        var first = Catalog.Read("test.mod", entry, gifts, Resolve, "jp", directory);
        var other = Catalog.Read("other.mod", entry, gifts, Resolve, "kr", directory);
        var second = Catalog.Read("test.mod", (XmlElement)document.SelectSingleNode("/BattleSymbols/Symbol[@id='2']"),
            gifts, Resolve, "en", directory);
        Program.Require(first.Name == "星読みの瞳" && other.Name == "Stargazer's Eye" && first.Info.Resource == "eye" &&
            first.Info.Stat.Hp == 8 && first.Info.Stat.Break == 5 && first.Speed == 2 && first.SResist == 1 &&
            first.PBResist == -1 && first.HResist == 0 && first.Condition.Length > 0, "Battle symbol stats and language.");
        Program.Require(second.PassiveCost == 2 && second.SpeedDice == 1 && second.StartHand == 1 &&
            second.StartLight == 1 && second.MaxLight == 2 && second.Scripts.Length == 0, "Invalid equipment example.");
        var third = Catalog.Read("test.mod", (XmlElement)document.SelectSingleNode("/BattleSymbols/Symbol[@id='3']"),
            gifts, Resolve, "en", directory);
        var products = new XmlDocument { XmlResolver = null };
        products.Load(Path.Combine(folder, "BEPFTU.Shop", "Products.xml"));
        Program.Require(first.Rewards.Count == 0 && first.GrantScripts.Length == 1 &&
            first.GrantScripts[0] == typeof(BEPCustomBattleSymbol_ObserveStars) &&
            second.GrantScripts.Length == 0 && !second.Rewards[new LorId(1)] && second.Rewards[new LorId(2)] &&
            third.Rewards.Count == 0 && third.Id.id == 3 &&
            products.SelectSingleNode("/LibraryShop[@version='1']/Product[@kind='BattleSymbol' and @itemId='3' and @price='120']") != null,
            "Incorrect grant script, participation, victory or shop symbol sample.");
        var art = first.Artwork;
        Program.Require(art != null && File.Exists(art.Front.Path) && File.Exists(art.Side.Path) &&
            art.Front.Path != art.Side.Path && art.IconPath == art.Front.Path && second.Artwork == null,
            "Missing packaged PNG or incorrect appearance fallback.");
        var image = (XmlElement)entry["Image"].CloneNode(true);
        image.RemoveAttribute("side");
        image.SetAttribute("icon", "Images/Icon.png");
        image.SetAttribute("scale", "1.5");
        image.SetAttribute("x", "-0.125");
        image.SetAttribute("sideY", "0.25");
        var single = SymbolArtwork.Read(image, directory);
        Program.Require(single.Front.Path == single.Side.Path && single.IconPath != single.Front.Path &&
            single.Side.Scale == 1.5f && single.Side.X == -.125f && single.Side.Y == .25f && single.Front.Y == 0,
            "Single PNG, profile defaults or per-view adjustments failed.");
        Program.Require(Catalog.Register(first) && Catalog.Register(other) && Catalog.Register(second) &&
            !Catalog.Register(first) && Catalog.Find(first.Info.id) == first && Catalog.Find(other.Id) == other &&
            first.Info.id != other.Info.id && Catalog.Find(new GiftModel(gifts[0])) == null, "Symbol package isolation.");
        var effects = new List<PassiveAbilityBase>();
        GiftScripts.Append(first, effects);
        GiftScripts.Append(first, effects);
        Program.Require(effects.Count == 2 && effects[0] is BEPCustomBattleSymbol_Stargazer &&
            effects[0] != effects[1] && effects[0].isHide &&
            effects[0].name == first.Name && effects[1].desc == first.Description, "Gift scripts must be per wearer.");

        var unit = (UnitDataModel)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(UnitDataModel));
        unit.giftInventory = new GiftInventory(unit);
        var example = Catalog.Read("example.mod", entry, gifts, Resolve, "en", directory);
        var reserved = new HashSet<int> { 1000000012 };
        example.Info.id = 1000000012;
        Program.Require(!Catalog.Register(example, reserved), "A symbol reused a reserved gift ID.");
        example.Info.id = 0;
        Program.Require(Catalog.Register(example, reserved) && ObservationRewards.Grant(unit) &&
            !ObservationRewards.Grant(unit) && BattleSymbols.HasSymbol(unit, example.Id),
            "Packaged C# example failed to grant its symbol exactly once.");
        Program.Require(BattleSymbols.TryGrant(unit, first.Id) && !BattleSymbols.TryGrant(unit, first.Id) &&
            !BattleSymbols.TryGrant(unit, LorId.None) && BattleSymbols.HasSymbol(unit, first.Id) &&
            !BattleSymbols.HasSymbol(unit, first.Id, true) && !BattleSymbols.HasSymbol(unit, other.Id) &&
            BattleSymbols.TryEquip(unit, first.Id) && BattleSymbols.HasSymbol(unit, first.Id, true) &&
            BattleSymbols.TryUnequip(unit, first.Id) && !BattleSymbols.HasSymbol(unit, first.Id, true),
            "Grant, ownership or equipment query failed.");
        entry["Stats"].SetAttribute("Resist", "2");
        var global = Catalog.Read("test.mod", entry, gifts, Resolve, "en", directory);
        Program.Require(global.PResist == 2 && global.SBResist == 2 && global.SResist == 1 && global.PBResist == -1,
            "Individual resistance values should override the global value.");
        void Reject(XmlElement xml)
        {
            bool invalid = false;
            try { Catalog.Read("invalid", xml, gifts, Resolve, "en", directory); }
            catch (InvalidDataException) { invalid = true; }
            Program.Require(invalid, "Invalid symbol accepted: " + xml.OuterXml);
        }
        foreach (string invalid in new[] { "../escape.png", Path.GetFullPath(art.Front.Path), "Images/icon.txt", "" })
        {
            var bad = (XmlElement)entry.CloneNode(true);
            bad["Image"].SetAttribute("path", invalid);
            Reject(bad);
        }
        foreach (string invalid in new[] { "-1", "0", "NaN", "INF" })
        {
            var bad = (XmlElement)entry.CloneNode(true);
            bad["Image"].SetAttribute("sideScale", invalid);
            Reject(bad);
        }
        entry.SetAttribute("appearanceId", "9");
        Reject(entry);
        entry.RemoveAttribute("appearanceId");
        entry["Stats"].SetAttribute("PassiveCost", "-1");
        Reject(entry);
        entry["Stats"].RemoveAttribute("PassiveCost");
        entry["script"].InnerText = "Absent";
        Reject(entry);
        Console.WriteLine("PASS battle symbol XML examples, package IDs, scripts, stats and ownership API.");
    }
}
