using System;
using BEPFTU.BattlePageDescSize;

internal static class BattlePageDescSizeChecks
{
    internal static void Run()
    {
        foreach (string invalid in new[] { null, "", "0", "9", "21", "99999999999", "1,5", "abc" })
            Program.Require(SizeSettings.Parse(invalid) == SizeSettings.Default, "Invalid page scale must fall back to the configured default.");
        for (int i = 10; i <= 20; i++)
            Program.Require(SizeSettings.Parse(" " + i + "\n") == i, "Page scale must round-trip in tenths.");

        var rows = new[] { 62f, 22f, 42f, 22f };
        DescriptionLayout.FitRows(rows, 22, 160);
        Program.Require(rows[0] == 62 && rows[2] == 42, "Do not shrink a page that already fits.");
        DescriptionLayout.FitRows(rows, 22, 118);
        Program.Require(rows[0] == 42 && rows[1] == 22 && rows[2] == 32 && rows[3] == 22,
            "Long page and die effects must share the available lines without squeezing other dice.");
        DescriptionLayout.FitRows(rows, 22, 88);
        DescriptionLayout.FitRows(rows, 22, 88);
        Program.Require(Array.TrueForAll(rows, x => x == 22), "Minimum-height rows must remain stable.");
        Console.WriteLine("Battle Page description size checks passed.");
    }
}
