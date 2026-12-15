using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using BEPFTU.Base;
using BEPKeywordSet;
using DeviceOfHermes;
using LOR_DiceSystem;
using UnityEngine;
using Action = BEPKeywordSet.Hand_PageActions.Hand_Action;

// Resolved from a separate assembly just like another mod's script.
public sealed class BEPExtraKeyword_PackageProbe : BEPExtraKeyword_Base
{
    internal static readonly List<string> Calls = new List<string>();
    internal static ExtraKeywordContext Last;

    private bool Record(ExtraKeywordContext context, string key)
    {
        Last = context;
        Calls.Add(context.Id + "." + key + "." + context.GetArgument("Amount"));
        return context.GetArgument("Consume") == "true";
    }

    public override bool OnTab(ExtraKeywordContext context) => Record(context, "Tab");
    public override bool OnShift(ExtraKeywordContext context) => Record(context, "Shift");
    public override bool OnA(ExtraKeywordContext context) => Record(context, "A");
}

internal static class ExtraKeywordXmlChecks
{
    private static readonly List<string> Warnings = new List<string>();

    internal static void Run()
    {
        var previous = Page_Keywords.Catalog;
        var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
        try
        {
            var catalog = new KeywordCatalog(Warnings.Add);
            Page_Keywords.Catalog = catalog;
            catalog.Load(ModPaths.ModRoot);
            CheckBuiltIns();
            Program.Require(Warnings.Count == 0, string.Join(Environment.NewLine, Warnings));

            var folder = directory.CreateSubdirectory("BEPFTU.ExtraKeyword");
            File.WriteAllText(Path.Combine(folder.FullName, "ExtraKeywords.xml"), @"<ExtraKeywords>
                <Keyword Id='Banned' Effect='Choice'/>
                <Keyword Id='Broken' Effect='MissingScript'/>
                <Keyword Id='Empty'/>
                <Keyword Id='LongWait' Effect='Reminiscence' Wait='4' Tooltip='WaitFour'/>
                <Keyword Id='AltChoice' Effect='Choice' ID='8' Key='A' Tooltip='CustomChoice'/>
                <Keyword Id='First' Effect='PackageProbe' Amount='3' Tooltip='ProbeText'/>
                <Keyword Id='Second' Effect='PackageProbe' Amount='7' Consume='true' Tooltip='ProbeText'/>
                <Keyword Id='Third' Effect='PackageProbe'/>
            </ExtraKeywords>");
            catalog.Load(directory.FullName);
            Program.Require(Warnings.Count == 3 && catalog.Find("Broken") == null && catalog.Find("Empty") == null &&
                catalog.Find("Banned").Effect is BEPExtraKeyword_Banned, "Incorrect handling of invalid keyword definitions.");
            Warnings.Clear();
            CheckOverrides();
            CheckCallbacks();
            CheckActions();
            CheckBuffTiming();
            CheckPersonalRecollection();
            Program.Require(Warnings.Count == 0, string.Join(Environment.NewLine, Warnings));
            CheckInvalid();
        }
        finally
        {
            Page_Keywords.Catalog = previous;
            directory.Delete(true);
        }
        Console.WriteLine("PASS ExtraKeyword XML, li arguments, compatibility, tooltips, key actions, buff timing and personal E.G.O. copies.");
    }

    private static LorId Read(int number, string list, string other = "")
    {
        var doc = new XmlDocument();
        doc.LoadXml("<Card>" + other + (list == null ? "" : "<BEPExtraKeyword>" + list + "</BEPExtraKeyword>") + "</Card>");
        var id = new LorId("test.extrakeyword", number);
        Page_Keywords.ReadPage(doc.DocumentElement, id);
        return id;
    }

    private static List<string> Tooltips(LorId id)
    {
        var output = new List<string>();
        Page_Keywords.AddTooltips(new DiceCardXmlInfo(id), output);
        return output;
    }

    private static void CheckBuiltIns()
    {
        var simple = Read(1, "<li>Banned</li><li>Reminiscence</li><li>Instant</li><li>Poison</li>");
        Program.Require(Page_Keywords.IsBanned(simple) && Page_Keywords.TryGetRecollectionWait(simple, out int wait) && wait == 1 &&
            Tooltips(simple).SequenceEqual(new[] { "BEPBanned", "BEPReturnCard", "BEPInstant", "BEPPoison" }),
            "A bare keyword or tooltip was lost.");

        var current = Read(2, @"<li> Banned </li>
            <li>Reminiscence<Wait>2</Wait></li>
            <li Count='3'>GroupCombat</li>
            <li ID='102'>Choice</li>
            <li>Evolution<Uses>4</Uses><ID>103</ID><Pid>@origin</Pid></li>
            <li Cost='1' Script=' Burn '>Incineration</li>");
        var old = Read(3, null, @"<Keyword>Other</Keyword><Keyword>BEPBanned</Keyword><Recollection Wait='2'/>
            <GroupCombat Count='3'/><Choice ID='102'/><Evolution Uses='4' ID='103' Pid=' @origin '/>
            <Incineration Cost='1' Script='Burn'/><BasePower Value='-2'/>");
        foreach (var page in new[] { current, old })
        {
            Program.Require(Page_Keywords.IsBanned(page) && Page_Keywords.TryGetRecollectionWait(page, out wait) && wait == 2 &&
                Page_Keywords.GetGroupCombatCount(page) == 3 && Page_Keywords.TryGetChoiceTarget(page, out var target) &&
                target == new LorId(page.packageId, 102) && Page_Keywords.TryGetEvolution(page, out int uses, out var evo) &&
                uses == 4 && evo == new LorId(103) && Page_Keywords.IsEvolutionTarget(evo) &&
                Page_Keywords.TryGetIncinerationCost(page, out int cost) && cost == 1 &&
                Page_Keywords.GetIncinerationScripts(page).SequenceEqual(new[] { "Burn" }),
                "Incorrect arguments for " + page);
        }
        Program.Require(Page_Keywords.TryGetBasePower(old, out int power) && power == -2 &&
            Page_Keywords.IsBanned(Read(4, null, "<Banned/>")), "Legacy card properties lost.");
    }

    private static void CheckOverrides()
    {
        var page = Read(5, "<li>LongWait</li><li ID='9'>AltChoice</li><li Key='Shift'>Incineration</li>",
            "<Recollection Wait='2'/><Choice ID='7'/><Banned/>");
        Program.Require(Page_Keywords.IsBanned(page) && Page_Keywords.TryGetRecollectionWait(page, out int wait) && wait == 4 &&
            Page_Keywords.TryGetChoiceTarget(page, out var target) && target.id == 9 &&
            Page_Keywords.TryGetIncinerationCost(page, out int cost) && cost == 0 &&
            Page_Keywords.ActionKey<BEPExtraKeyword_Incineration>(page) == KeyCode.LeftShift &&
            Page_Keywords.ActionKey<BEPExtraKeyword_Choice>(page) == KeyCode.A &&
            Tooltips(page).SequenceEqual(new[] { "WaitFour", "CustomChoice", "BEPIncinerationShift", "BEPBanned" }),
            "New entries should override matching old tags only, including aliases.");

        Page_Keywords.SetGeneratedPageKeywords(page, 6, null);
        Program.Require(!Page_Keywords.IsBanned(page) && !Page_Keywords.HasIncineration(page) &&
            !Page_Keywords.TryGetChoiceTarget(page, out _) && Page_Keywords.ActionKey<BEPExtraKeyword_Choice>(page) == null &&
            Tooltips(page).SequenceEqual(new[] { "BEPReturnCard" }), "Generated face leaked static keywords.");
        Page_Keywords.SetGeneratedPageKeywords(page, 0, null);
        Program.Require(Page_Keywords.IsBanned(page) && !Page_Keywords.TryRegisterChoiceTarget(page, new LorId(10)),
            "Static keywords lost when clearing generated face.");
        var alternate = Read(6, "<li Key='A' ID='7'>Choice</li><li Key='Tab'>Incineration</li>");
        Program.Require(Tooltips(alternate).SequenceEqual(new[] { "ChangePageChoiceA", "BEPIncineration" }) &&
            Page_Keywords.ActionKey<BEPExtraKeyword_Incineration>(alternate) == KeyCode.Tab,
            "Wrong description or action for a key override.");
    }

    private static void CheckCallbacks()
    {
        var id = Read(7, "<li>First<Amount>12</Amount></li><li>Second</li><li>Third</li>");
        var card = BattleDiceCardModel.CreatePlayingCard(new DiceCardXmlInfo(id));
        var owner = new BattleUnitModel(1) { faction = Faction.Player };
        var calls = BEPExtraKeyword_PackageProbe.Calls;
        foreach (var key in new[] { KeyCode.A, KeyCode.Tab, KeyCode.LeftShift, KeyCode.RightShift })
        {
            calls.Clear();
            string name = key == KeyCode.LeftShift || key == KeyCode.RightShift ? "Shift" : key.ToString();
            Program.Require(Page_Keywords.Dispatch(card, owner, true, key, key != KeyCode.A) &&
                calls.SequenceEqual(new[] { "First." + name + ".12", "Second." + name + ".7" }), "Callback order for " + key);
            var context = BEPExtraKeyword_PackageProbe.Last;
            Program.Require(context.Card == card && context.Owner == owner && context.IsSelected &&
                context.ShiftHeld == (key != KeyCode.A) && context.GetArgument("Missing") == null, "Wrong keyword context.");
        }
        Program.Require(Tooltips(id).SequenceEqual(new[] { "ProbeText" }), "Duplicate or missing custom tooltip.");
        var another = BattleDiceCardModel.CreatePlayingCard(new DiceCardXmlInfo(Read(8, "<li>First</li>")));
        calls.Clear();
        Program.Require(!Page_Keywords.Dispatch(another, owner, false, KeyCode.A, false) &&
            calls.SequenceEqual(new[] { "First.A.3" }), "An argument leaked across cards or unused input was consumed.");
    }

    private static void CheckActions()
    {
        Action Pick(KeyCode key, bool shift = false, bool selected = false, bool burn = true, bool flip = true,
            KeyCode? burnKey = null, KeyCode? flipKey = null)
            => Hand_PageActions.ResolveAction(key, shift, selected, burn, flip, burnKey, flipKey);
        Program.Require(Pick(KeyCode.Tab) == Action.Discard && Pick(KeyCode.Tab, true, true) == Action.Flip &&
            Pick(KeyCode.Tab, true, flip: false) == Action.None && Pick(KeyCode.Tab, burn: false) == Action.Flip &&
            Pick(KeyCode.Tab, selected: true, burn: false) == Action.None && Pick(KeyCode.A) == Action.None &&
            Pick(KeyCode.LeftShift, true) == Action.None, "Default input precedence changed.");
        Program.Require(Pick(KeyCode.A, flipKey: KeyCode.A) == Action.Flip &&
            Pick(KeyCode.Tab, burn: false, flipKey: KeyCode.A) == Action.None &&
            Pick(KeyCode.RightShift, true, burnKey: KeyCode.LeftShift) == Action.Discard &&
            Pick(KeyCode.A, burnKey: KeyCode.A) == Action.Discard &&
            Pick(KeyCode.Tab, burnKey: KeyCode.A) == Action.Flip, "Key remapping failed.");
    }

    private static void CheckBuffTiming()
    {
        var unit = new BattleUnitModel(1);
        var buffs = unit.bufListDetail;
        var active = buffs.GetActivatedBufList();
        var expired = new Instant_Buff();
        expired.Destroy();
        active.Add(expired);
        var next = new Instant_Buff { stack = 2 };
        var later = new Instant_Buff { stack = 7 };
        buffs.GetReadyBufList().Add(next);
        buffs.GetReadyReadyBufList().Add(later);
        Keyword_Utilities.AddInstantNextScene(unit, 3);
        Program.Require(next.stack == 5 && later.stack == 7 && buffs.GetReadyBufList().Count == 1 &&
            !Keyword_Utilities.HasInstant(unit), "Instant crossed Scene queues.");
        var instant = new Instant_Buff { stack = 4 };
        active.Add(instant);
        Program.Require(Instant_Buff.Active(unit) == instant && Keyword_Utilities.HasInstantAtLeast(unit, 4) &&
            !Keyword_Utilities.HasInstantAtLeast(unit, 5), "Instant must use only active, surviving stacks.");

        var poison = new Poison_Buff { stack = int.MaxValue - 1 };
        active.Add(poison);
        Keyword_Utilities.AddPoison(unit, 3);
        Program.Require(Keyword_Utilities.GetPoison(unit) == int.MaxValue, "Active Poison stacks overflowed.");
        poison.Destroy();
        Program.Require(!Keyword_Utilities.HasPoison(unit) && Keyword_Utilities.GetPoison(null) == 0,
            "Destroyed Poison or a missing owner supplied stacks.");
    }

    private static void CheckPersonalRecollection()
    {
        var unit = new BattleUnitModel(1);
        unit.allyCardDetail.Init(new List<DiceCardXmlInfo>());
        var personal = unit.personalEgoDetail;
        personal.Init();
        var info = new DiceCardXmlInfo(new LorId("test.extrakeyword", 12));
        info.optionList.Add(CardOption.EgoPersonal);
        var page = BattleDiceCardModel.CreatePlayingCard(info);
        var other = BattleDiceCardModel.CreatePlayingCard(info);
        var piles = new[] { DeckExtension.All(personal), DeckExtension.Hand(personal),
            DeckExtension.Reserved(personal), DeckExtension.Uses(personal) };
        foreach (var pile in piles) pile.AddRange(new[] { page, other });
        unit.bufListDetail.GetActivatedBufList().Add(new Recollection_Buff());
        Keyword_Utilities.ReturnCard(unit, page, 2);
        Program.Require(Keyword_Utilities.TryGetRecollectionRemaining(unit, page, out int turns) && turns == 2 &&
            piles.All(pile => pile.Count == 1 && pile[0] == other) && other.XmlData.IsPersonal() && !page.XmlData.IsPersonal(),
            "Reminiscence must detach only the waiting physical copy from every personal E.G.O. pile.");
    }

    private static void CheckInvalid()
    {
        var page = Read(10, @"<li>Missing</li><li>Choice<ID>10</ID></li><li Wait='0'>Reminiscence</li>
            <li Cost='-1'>Incineration</li><li Uses='1' ID='-1'>Evolution</li>
            <li Count='3'>GroupCombat<Count>4</Count></li><li ID='8' Key='Z'>Choice</li><li>Banned</li><li>Banned</li>");
        Program.Require(Warnings.Count == 8 && Page_Keywords.IsBanned(page) && !Page_Keywords.TryGetChoiceTarget(page, out _) &&
            !Page_Keywords.TryGetRecollectionWait(page, out _) && Page_Keywords.GetGroupCombatCount(page) == 0 &&
            !Page_Keywords.HasIncineration(page) && !Page_Keywords.TryGetEvolution(page, out _, out _),
            "Bad entries should warn and leave valid siblings intact. " + string.Join(" / ", Warnings));
        var legacy = Read(11, null, "<Recollection/><Choice ID='11'/><Incineration/>");
        Program.Require(Warnings.Count == 10 && !Page_Keywords.TryGetRecollectionWait(legacy, out _) &&
            !Page_Keywords.TryGetChoiceTarget(legacy, out _) && Page_Keywords.TryGetIncinerationCost(legacy, out int cost) &&
            cost == 0, "Legacy validation changed.");
    }
}
