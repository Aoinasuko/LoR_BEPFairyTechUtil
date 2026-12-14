using System;
using System.Linq;
using BEPFTU.ReceptionList;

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
    }
}
