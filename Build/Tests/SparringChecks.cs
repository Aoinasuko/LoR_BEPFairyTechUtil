using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using BEPFTU.Base;
using LOR_DiceSystem;

internal static class SparringChecks
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    internal static void Run(string package)
    {
        var assembly = Assembly.LoadFrom(Path.Combine(package, "Features", "SimulationBattle", "BEPFTU.SimulationBattle.dll"));
        var export = assembly.GetType("BEPFTU.SimulationBattle.FormationShare+ExportData", true);
        var data = Activator.CreateInstance(export, true);
        var mods = (HashSet<string>)export.GetField("Required", Members).GetValue(data);
        var features = (SortedSet<string>)export.GetField("RequiredFeatures", Members).GetValue(data);
        Program.Require(mods.SetEquals(new[] { ModPaths.PackageId, "DeviceOfHermes" }) && features.SetEquals(new[] { "SimulationBattle" }),
            "Vanilla sparring unexpectedly requires another feature or mod.");

        var require = export.GetMethod("Require", Members);
        foreach (var id in new[] { "BEPFTU.Shop", "BEPFTU.PageAppend", "BEPFTU.ExtraKeyword", "example.pages", "example.pages" })
            require.Invoke(data, new object[] { id });
        Program.Require(mods.SetEquals(new[] { ModPaths.PackageId, "DeviceOfHermes", "example.pages" }) &&
            features.SetEquals(new[] { "SimulationBattle", "PageAppend", "Shop", "ExtraKeyword" }),
            "Optional features and content mod requirements should be recorded separately.");

        var roster = assembly.GetType("BEPFTU.SimulationBattle.FormationRoster", true);
        var one = roster.GetMethod("One", Members);
        var doc = new XmlDocument { XmlResolver = null };
        doc.LoadXml("<EquippedBook/>");
        var args = new object[] { doc.DocumentElement, "Accessory", true };
        Program.Require(one.Invoke(null, args) == null, "An empty accessory slot is valid.");
        doc.DocumentElement.AppendChild(doc.CreateElement("Accessory"));
        Program.Require(one.Invoke(null, args) == doc.DocumentElement.FirstChild, "An accessory slot could not be read.");
        doc.DocumentElement.AppendChild(doc.CreateElement("Accessory"));
        bool rejected = false;
        try { one.Invoke(null, args); }
        catch (TargetInvocationException e) when (e.InnerException is InvalidDataException) { rejected = true; }
        Program.Require(rejected, "Multiple accessories on a single key page were accepted.");

        var composition = assembly.GetType("BEPFTU.SimulationBattle.FormationComposition", true);
        doc.LoadXml("<Recipes><Recipe id='1'/><Recipe id='1'/></Recipes>");
        rejected = false;
        try { Activator.CreateInstance(composition, Members, null, new object[] { doc, null, doc.DocumentElement }, null); }
        catch (TargetInvocationException e) when (e.InnerException is InvalidDataException) { rejected = true; }
        Program.Require(rejected, "Duplicate formation recipes were accepted.");
        Console.WriteLine("PASS sparring mod and feature requirements, accessory slots and duplicate recipe rejection.");
        CheckBattleHooks(assembly);
    }

    private static void CheckBattleHooks(Assembly assembly)
    {
        var perspective = assembly.GetType("BEPFTU.SimulationBattle.FloorRewardPerspective", true);
        var targets = (IEnumerable<MethodBase>)perspective.GetMethod("TargetMethods", Members).Invoke(null, null);
        Program.Require(targets.All(method => method != null) && perspective.GetField("Emotion", Members).GetValue(null) != null,
            "A sparring floor reward hook could not be resolved.");

        var actions = assembly.GetType("BEPFTU.SimulationBattle.OpponentHandActions", true);
        var committing = actions.GetField("committingBurn", Members);
        var admit = actions.GetMethod("Admission", Members);
        var unit = new BattleUnitModel(1);
        unit.allyCardDetail.Init(new List<DiceCardXmlInfo>());
        var info = new DiceCardXmlInfo(new LorId("test.sparring", 1));
        var page = BattleDiceCardModel.CreatePlayingCard(info);
        var duplicate = BattleDiceCardModel.CreatePlayingCard(info);
        unit.allyCardDetail.AddCardToHand(duplicate);
        var snapshot = unit.allyCardDetail.GetHand();
        var previous = committing.GetValue(null);
        try
        {
            committing.SetValue(null, unit);
            var args = new object[] { unit, page, false };
            admit.Invoke(null, args);
            Program.Require(!(bool)args[2], "Burn admitted a different physical copy of a page.");
            unit.allyCardDetail.AddCardToHand(page);
            admit.Invoke(null, args);
            Program.Require((bool)args[2] && snapshot.Single() == duplicate,
                "Burn must inspect the current hand without changing previous trial observations.");
        }
        finally { committing.SetValue(null, previous); }
        Console.WriteLine("PASS sparring floor hooks and current hand membership with duplicate page IDs.");
    }
}
