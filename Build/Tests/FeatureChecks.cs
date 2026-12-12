using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using BEPFTU.Base;

internal static class FeatureChecks
{
    internal static readonly string[] Expected = {
        "Base", "ExtraMenu", "ExtraManual", "ExtraHand", "BattleFormation", "UI", "CustomReceptionLine",
        "ReceptionList", "ExtraDice", "ExtraKeyword", "FixKeywordDesc", "PageAppend", "PageAppendReception", "Raid", "Shop", "SimulationBattle", "PageExplorationBattle"
    };

    private static void Initialize(string manifest, string settings)
    {
        typeof(Features).GetMethod("Initialize", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { manifest, settings });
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
            Program.Require(Expected.All(Features.IsEnabled), "New installs should enable all features.");
            var loaded = typeof(Features).GetMethod("Loaded", BindingFlags.NonPublic | BindingFlags.Static);
            foreach (var feature in Expected) loaded.Invoke(null, new object[] { feature });

            foreach (var feature in Features.All)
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
            // Simulate an older selection missing the two new independently selectable modules.
            edited.DocumentElement.RemoveChild(edited.SelectSingleNode("/Selection/Feature[@id='SimulationBattle']"));
            var fix = edited.SelectSingleNode("/Selection/Feature[@id='FixKeywordDesc']");
            edited.DocumentElement.RemoveChild(fix);
            ((XmlElement)edited.SelectSingleNode("/Selection/Feature[@id='ExtraKeyword']")).SetAttribute("enabled", "false");
            edited.Save(settings);
            Initialize(manifest, settings);
            Program.Require(Features.IsEnabled("FixKeywordDesc") && !Features.IsEnabled("ExtraKeyword") && !Features.IsEnabled("Shop"),
                "An existing selection should enable the new fix and preserve disabled features.");
            Program.Require(Features.IsEnabled("SimulationBattle"), "An older selection should enable sparring.");
            Program.Require(!Features.IsEnabled("PageExplorationBattle"), "Exploration requires ExtraKeyword.");
            Features.SetEnabled("SimulationBattle", false);
            Features.SetEnabled("FixKeywordDesc", false);
            Features.SetEnabled("ExtraKeyword", true);
            Initialize(manifest, settings);
            Program.Require(!Features.IsEnabled("FixKeywordDesc") && Features.IsEnabled("ExtraKeyword"),
                "Disabling the fix should persist independently of ExtraKeyword.");

            Program.Require(!Features.IsEnabled("SimulationBattle") && Features.IsEnabled("PageAppend") && !Features.IsEnabled("Shop"),
                "Sparring must toggle independently of key page fusion and accessories.");
            edited.Load(settings);
            foreach (var id in new[] { "Base", "ExtraMenu", "PageAppend" })
                ((XmlElement)edited.SelectSingleNode("/Selection/Feature[@id='" + id + "']")).SetAttribute("enabled", "false");
            edited.Save(settings);
            Initialize(manifest, settings);
            Program.Require(Features.IsEnabled("Base") && Features.IsEnabled("ExtraMenu") &&
                !Features.IsEnabled("PageAppendReception"), "Edited selections bypassed mandatory or dependency constraints.");
            Console.WriteLine("PASS {0} feature choices, upgrades, mandatory features, independent settings, dependency propagation and restart persistence.", Expected.Length);
        }
        finally { Directory.Delete(temporary, true); }
    }
}
