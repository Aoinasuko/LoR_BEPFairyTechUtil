using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BEPFTU.ReceptionList;
using Mod;

internal static class ReceptionListChecks
{
    internal static void Run()
    {
        var first = new ReceptionEntry(new StageClassInfo { chapter = 3 }, "南部事務所");
        var second = new ReceptionEntry(new StageClassInfo { chapter = 5 }, "南部事務所");
        var other = new ReceptionEntry(new StageClassInfo { chapter = 5 }, "City Library");
        var ungraded = new ReceptionEntry(new StageClassInfo { chapter = 0, stageName = "特別招待" }, "Unknown");
        var entries = new[] { first, second, other, ungraded };
        var mod = new ReceptionGroup("Two Chapters", 0, "test.groups", entries);
        Program.Require(mod.MatchingEntries("事務", 0).SequenceEqual(new[] { first, second }) &&
                        mod.MatchingEntries("事務", 5).Single() == second &&
                        mod.MatchingEntries("事務", 7).Count == 0,
            "Search and danger level should intersect within a mixed-chapter mod.");
        Program.Require(mod.MatchingEntries("CHAPTERS", 5).SequenceEqual(new[] { second, other }) &&
                        mod.MatchingEntries("Test.Groups", 3).Single() == first &&
                        mod.MatchingEntries("LIBra", 0).Single() == other,
            "Filter by mod title, package ID or reception name regardless of capitalization.");
        Program.Require(mod.MatchingEntries("特別", 0).Single() == ungraded &&
                        mod.MatchingEntries("", 5).SequenceEqual(new[] { second, other }) &&
                        mod.MatchingEntries("", 0).SequenceEqual(entries) && second.Name == "南部事務所  2",
            "Reset should preserve ungraded stages, duplicate numbering and original order.");
        var chapter = new ReceptionGroup("都市悪夢", 5, "", new[] { other });
        Program.Require(chapter.MatchingEntries("悪夢", 0).Single() == other &&
                        chapter.MatchingEntries("悪夢", 3).Count == 0, "Chapter matches must also respect the danger filter.");
        Console.WriteLine("PASS reception text search, mixed danger levels, duplicate names and reset.");
        CheckHiddenReceptions();
    }

    private static void CheckHiddenReceptions()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "BEPFTU-Receptions-" + Guid.NewGuid().ToString("N")));
        var warnings = new List<string>();
        ModContentInfo ModWithStages(string package, string path)
        {
            var info = new Workshop.NormalInvitation { version = "1.1" };
            info.workshopInfo.uniqueId = package;
            info.fileInfo.stageFile = new Workshop.FileInfo { relativePath = path, isFileExist = true };
            return new ModContentInfo(default, info, dir) { activated = true };
        }
        try
        {
            File.WriteAllText(Path.Combine(dir.FullName, "Stages.xml"), @"<StageXmlRoot>
              <Stage id='1'><HideFromReceptionList>true</HideFromReceptionList></Stage>
              <Stage id='2'><HideFromReceptionList>false</HideFromReceptionList></Stage>
              <Stage id='3'/>
              <Stage id='4'><HideFromReceptionList> 1 </HideFromReceptionList></Stage>
              <Stage id='5'><HideFromReceptionList>0</HideFromReceptionList></Stage>
              <Stage id='6'><HideFromReceptionList>typo</HideFromReceptionList></Stage>
              <Stage id='7'><Invitation><HideFromReceptionList>true</HideFromReceptionList></Invitation></Stage>
            </StageXmlRoot>");
            File.WriteAllText(Path.Combine(dir.FullName, "Other.xml"), "<StageXmlRoot><Stage id='1'/></StageXmlRoot>");
            File.WriteAllText(Path.Combine(dir.FullName, "Broken.xml"), "<StageXmlRoot>");
            var owner = ModWithStages("owner", @"\Stages.xml");
            var other = ModWithStages("other", "/Other.xml");
            var inactive = ModWithStages("inactive", "Stages.xml");
            inactive.activated = false;
            HiddenReceptions.Reload(new[] { ModWithStages("broken", "Broken.xml"), inactive, owner, other }, warnings.Add);
            var seen = HiddenReceptions.ForList();
            Program.Require(seen.SetEquals(new[] { new LorId("owner", 1), new LorId("owner", 4) }) &&
                            warnings.Count == 2 && warnings.Any(w => w.Contains("Stage 6")),
                "Only explicit, direct stage flags from active packages may hide receptions.");
            Program.Require(!seen.Add(new LorId("owner", 1)) && seen.Add(new LorId("other", 1)) &&
                            seen.Add(new LorId(1)) && HiddenReceptions.ForList().Count == 2,
                "A hidden ID must not affect vanilla, another package, or a later list opening.");
            HiddenReceptions.Reload(new[] { other }, warnings.Add);
            Program.Require(HiddenReceptions.ForList().Count == 0, "Reload retained a removed mod's hidden receptions.");
            Console.WriteLine("PASS reception visibility XML, package isolation, invalid settings and reload.");
        }
        finally { dir.Delete(true); }
    }
}
