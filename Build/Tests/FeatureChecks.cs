using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using BEPFTU.Base;

internal static class FeatureChecks
{
    private const string Editor = "DevAnimationEditer";

    internal static readonly string[] Expected = {
        "Base", "ExtraMenu", "ExtraManual", "ExtraHand", "BattleFormation", "UI", "CustomReceptionLine",
        "ReceptionList", "ExtraDice", "ExtraKeyword", "FixKeywordDesc", "SubTargetSelect", "PageAppend", "PageAppendReception",
        "Raid", "Shop", "SimulationBattle", "PageExplorationBattle",
        Editor, "Record", "BattlePageDescSize", "SwapLibrarian", "FavoriteFolder", "CustomBattleSymbol", "RuinaDuelPatch"
    };

    private static void Initialize(string manifest, string settings)
    {
        typeof(Features).GetMethod("Initialize", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { manifest, settings });
    }

    private static string[] ForLoading(params string[] mods)
    {
        var method = typeof(Features).GetMethod("ForLoading", BindingFlags.NonPublic | BindingFlags.Static);
        return ((IEnumerable<Feature>)method.Invoke(null, new object[] { mods })).Select(f => f.Id).ToArray();
    }

    private static void CheckAutomaticLoading(string manifest, string settings)
    {
        // The compiler cannot check the selection field used before ModContentInfo.activated is populated.
        var preloader = typeof(DeviceOfHermes.Boot.HermesInitializer).Assembly.GetType("DeviceOfHermes.Boot.HermesPreloader");
        var selection = preloader?.GetField("ActiveMods", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Program.Require(selection != null && typeof(IEnumerable<Mod.ModContentInfo>).IsAssignableFrom(selection.FieldType),
            "The installed Hermes version does not expose the startup mod selection expected by the loader.");
        const string patch = "RuinaDuelPatch";
        var automatic = Features.All.Single(f => f.Id == patch);
        Program.Require(automatic.Hidden && automatic.RequiresMod == "RuinaDuel" &&
            Features.Visible.Select(f => f.Id).SequenceEqual(Expected.Where(id => id != patch)),
            "Duel integration must leave all existing menu entries and their order unchanged.");
        var normal = Expected.Where(id => id != "Base" && id != patch && id != Editor && id != "Record");
        Program.Require(ForLoading().SequenceEqual(normal) &&
            ForLoading("3777948888", "ruinaduel", "RuinaDuelAddon").SequenceEqual(normal),
            "Unrelated or inactive mods must not load duel integration.");
        Program.Require(ForLoading("RuinaDuel").SequenceEqual(normal.Concat(new[] { patch })),
            "Missing automatic duel integration.");
        Features.SetEnabled(patch, false);
        Program.Require(!File.Exists(settings), "A hidden module was manually toggled.");
        File.WriteAllText(settings, "<Selection version='1'><Feature id='RuinaDuelPatch' enabled='false'/></Selection>");
        Initialize(manifest, settings);
        Program.Require(ForLoading("RuinaDuel").Contains(patch), "A stale selection disabled automatic integration.");
        Features.SetEnabled("Shop", false);
        Program.Require(!File.ReadAllText(settings).Contains(patch) && ForLoading("RuinaDuel").Contains(patch) &&
            !ForLoading("RuinaDuel").Contains("Shop"), "The automatic feature leaked into user preferences.");
        Features.SetEnabled("Shop", true);
        Console.WriteLine("PASS automatic loading by activated mod ID and hidden feature settings.");
    }

    internal static void Run(string package)
    {
        string manifest = Path.Combine(package, "BEPFTU.Base", "Features.xml");
        string temporary = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "BEPFTU-check-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            string settings = Path.Combine(temporary, "Features.xml");
            Initialize(manifest, settings);
            Program.Require(new HashSet<string>(Features.All.Select(f => f.Id)).SetEquals(Expected), "Unexpected feature catalog.");
            Program.Require(new HashSet<string>(Features.All.Where(f => f.Required).Select(f => f.Id)).SetEquals(new[] { "Base", "ExtraMenu" }),
                "Base and ExtraMenu must be mandatory.");
            Program.Require(Expected.All(id => Features.IsEnabled(id) == (id != Editor && id != "Record")),
                "Only the animation editor and battle recording should be off by default.");
            CheckAutomaticLoading(manifest, settings);
            Initialize(manifest, settings);
            Program.Require(!Features.IsEnabled(Editor) && !ForLoading().Contains(Editor),
                "Changing another preference enabled the editor.");
            Features.SetEnabled(Editor, true);
            Program.Require(!Features.IsActive(Editor), "The editor loaded in the current session.");
            Initialize(manifest, settings);
            Program.Require(ForLoading().Contains(Editor), "The editor was not loaded after opting in and restarting.");
            Features.SetEnabled(Editor, false);
            Initialize(manifest, settings);
            Program.Require(!ForLoading().Contains(Editor), "The editor loaded after opting out and restarting.");
            Features.SetEnabled(Editor, true);
            Features.SetEnabled("Record", true);
            Program.Require(!Features.IsActive("Record"), "Recording started without restarting.");
            Initialize(manifest, settings);
            Program.Require(ForLoading().Contains("Record"), "Recording missing after opt-in and restart.");
            var loaded = typeof(Features).GetMethod("Loaded", BindingFlags.NonPublic | BindingFlags.Static);
            foreach (var feature in Expected) loaded.Invoke(null, new object[] { feature });

            foreach (var feature in Features.Visible)
            {
                Features.SetEnabled(feature.Id, false);
                Program.Require(Features.IsEnabled(feature.Id) == feature.Required, "Wrong disabled state for " + feature.Id);
                Program.Require(Expected.All(Features.IsActive), "A change took effect in the current session.");
                Features.SetEnabled(feature.Id, true);
            }
            Features.SetEnabled("ExtraDice", false);
            Program.Require(!Features.IsEnabled("PageExplorationBattle"), "Exploration requires ExtraDice.");
            Features.SetEnabled("PageExplorationBattle", true);
            Program.Require(Features.IsEnabled("ExtraDice") && Features.IsEnabled("ExtraKeyword"), "Missing exploration prerequisites.");
            Features.SetEnabled("PageAppendReception", true);
            Features.SetEnabled("Shop", false);
            Features.SetEnabled("PageAppend", false);
            Initialize(manifest, settings);
            var disabled = new HashSet<string>(Expected.Where(id => !Features.IsEnabled(id)));
            Program.Require(disabled.SetEquals(new[] { "Shop", "PageAppend", "PageAppendReception" }), "Unexpected disabled set after restart.");
            Features.SetEnabled("PageAppendReception", true);
            Initialize(manifest, settings);
            Program.Require(Expected.All(id => Features.IsEnabled(id) == (id != "Shop")), "Prerequisite enable or independent setting was lost.");
            Program.Require(File.Exists(settings + ".bak"), "Previous selection backup is missing.");

            var edited = new XmlDocument();
            edited.Load(settings);
            // Simulate an older selection missing both default-on and default-off modules.
            edited.DocumentElement.RemoveChild(edited.SelectSingleNode("/Selection/Feature[@id='DevAnimationEditer']"));
            edited.DocumentElement.RemoveChild(edited.SelectSingleNode("/Selection/Feature[@id='Record']"));
            edited.DocumentElement.RemoveChild(edited.SelectSingleNode("/Selection/Feature[@id='SimulationBattle']"));
            edited.DocumentElement.RemoveChild(edited.SelectSingleNode("/Selection/Feature[@id='SubTargetSelect']"));
            edited.DocumentElement.RemoveChild(edited.SelectSingleNode("/Selection/Feature[@id='BattlePageDescSize']"));
            edited.DocumentElement.RemoveChild(edited.SelectSingleNode("/Selection/Feature[@id='SwapLibrarian']"));
            edited.DocumentElement.RemoveChild(edited.SelectSingleNode("/Selection/Feature[@id='FavoriteFolder']"));
            edited.DocumentElement.RemoveChild(edited.SelectSingleNode("/Selection/Feature[@id='CustomBattleSymbol']"));
            var fix = edited.SelectSingleNode("/Selection/Feature[@id='FixKeywordDesc']");
            edited.DocumentElement.RemoveChild(fix);
            ((XmlElement)edited.SelectSingleNode("/Selection/Feature[@id='ExtraKeyword']")).SetAttribute("enabled", "false");
            edited.Save(settings);
            Initialize(manifest, settings);
            Program.Require(Features.IsEnabled("FixKeywordDesc") && !Features.IsEnabled("ExtraKeyword") && !Features.IsEnabled("Shop"),
                "An existing selection should enable the new fix and preserve disabled features.");
            Program.Require(Features.IsEnabled("SimulationBattle"), "An older selection should enable sparring.");
            Program.Require(ForLoading().Contains("SubTargetSelect"), "Sub-target selection should load without ExtraKeyword on upgrade.");
            Program.Require(ForLoading().Contains("BattlePageDescSize"), "An older selection should enable Combat Page description size.");
            Program.Require(ForLoading().Contains("SwapLibrarian"), "An older selection should enable assistant librarian swapping.");
            Program.Require(ForLoading().Contains("FavoriteFolder"), "An older selection should enable favorite folders.");
            Program.Require(ForLoading().Contains("CustomBattleSymbol"), "An older selection should enable custom battle symbols.");
            Program.Require(!Features.IsEnabled(Editor) && !ForLoading().Contains(Editor),
                "An older selection should leave the editor off.");
            Program.Require(!Features.IsEnabled("Record") && !ForLoading().Contains("Record"),
                "An older selection must not start recording.");
            Program.Require(!Features.IsEnabled("PageExplorationBattle"), "Exploration requires ExtraKeyword.");
            Features.SetEnabled("SimulationBattle", false);
            Features.SetEnabled("FixKeywordDesc", false);
            Features.SetEnabled("SubTargetSelect", false);
            Features.SetEnabled("ExtraKeyword", true);
            Initialize(manifest, settings);
            Program.Require(!Features.IsEnabled("FixKeywordDesc") && Features.IsEnabled("ExtraKeyword"),
                "Disabling the fix should persist independently of ExtraKeyword.");
            Program.Require(ForLoading().Contains("BattlePageDescSize"), "Description size should load without FixKeywordDesc.");
            Program.Require(!ForLoading().Contains("SubTargetSelect") && ForLoading().Contains("ExtraKeyword"),
                "Enabling ExtraKeyword should not enable sub-target selection.");

            Program.Require(!Features.IsEnabled("SimulationBattle") && Features.IsEnabled("PageAppend") && !Features.IsEnabled("Shop"),
                "Sparring must toggle independently of key page fusion and accessories.");
            edited.Load(settings);
            foreach (var id in new[] { "Base", "ExtraMenu", "PageAppend" })
                ((XmlElement)edited.SelectSingleNode("/Selection/Feature[@id='" + id + "']")).SetAttribute("enabled", "false");
            edited.Save(settings);
            Initialize(manifest, settings);
            Program.Require(Features.IsEnabled("Base") && Features.IsEnabled("ExtraMenu") &&
                !Features.IsEnabled("PageAppendReception"), "Edited selections bypassed mandatory or dependency constraints.");
            Console.WriteLine("PASS {0} feature choices, upgrades, mandatory features, independent settings, dependency propagation and restart persistence.", Features.Visible.Count());
        }
        finally { Directory.Delete(temporary, true); }
    }
}
