using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BEPFTU.FavoriteFolder;
using UI;

internal static class FavoriteFolderChecks
{
    internal static void Run()
    {
        Catalog();
        CombatPages();
        KeyPageGroups();
        Console.WriteLine("Favorite folder storage, combat layout and individual Key Page groups passed.");
    }

    private static void Catalog()
    {
        string path = Path.Combine(Path.GetTempPath(), "FavoriteFolder-" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            var empty = FavoriteCatalog.Load(path);
            var names = new string[10];
            names[0] = " 速攻 & <守備> ";
            names[9] = new string('名', 24);
            var id = new LorId(42);
            var mod = new LorId("another.mod", 42);
            var catalog = empty.Update(id, 0, 1, names).Update(mod, 0, 10, names)
                .Update(id, 1, 10, names).Update(id, 2, 1, names);
            names[0] = "変更";
            Program.Require(empty.Folder(id, 0) == 0 && catalog.Name(1) == "速攻 & <守備>",
                "Changes to uncommitted names or assignments leaked into the saved catalog.");
            catalog.Save(path);
            catalog = FavoriteCatalog.Load(path);
            Program.Require(catalog.Folder(new LorId(42), 0) == 1 && catalog.Folder(mod, 0) == 10 &&
                catalog.Folder(id, 1) == 10 && catalog.Folder(id, 2) == 1 && catalog.Folder(id, 3) == 0 &&
                catalog.Name(1) == "速攻 & <守備>" && catalog.Name(10) == names[9] && catalog.Name(2) == "",
                "Page kinds, copies, packages or escaped folder names were lost on reload.");
            catalog.Update(id, 0, 10, names).Update(id, 1, 0, names).Save(path);
            var moved = FavoriteCatalog.Load(path);
            Program.Require(moved.Folder(id, 0) == 10 && moved.Folder(mod, 0) == 10 && moved.Folder(id, 1) == 0 &&
                moved.Folder(id, 2) == 1 && moved.Name(1) == "変更", "Folder move, rename or removal failed.");

            File.WriteAllText(path, @"<FavoriteFolders version=""1""><Folder number=""11""/></FavoriteFolders>");
            bool rejected = false;
            try { FavoriteCatalog.Load(path); }
            catch (InvalidDataException) { rejected = true; }
            Program.Require(rejected, "Invalid folder number accepted.");
        }
        finally { File.Delete(path); }
    }

    private static void CombatPages()
    {
        var cards = Enumerable.Range(0, 6).Select(_ => new DiceCardItemModel()).ToList();
        int[] numbers = { 0, 10, 1, 0, 10, 0 };
        int Folder(DiceCardItemModel card) => numbers[cards.IndexOf(card)];
        var expanded = new bool[11];
        var closed = CombatLayout.Build(cards, Folder, expanded);
        Program.Require(closed.Headers.SequenceEqual(new[] { 1, 10, 0, 0, 0 }) && closed.Counts[10] == 2 &&
            closed.Cards.Skip(2).SequenceEqual(new[] { cards[0], cards[3], cards[5] }),
            "Closed folders must precede normal pages in numeric order.");
        expanded[10] = true;
        var open = CombatLayout.Build(cards, Folder, expanded);
        Program.Require(open.Headers.SequenceEqual(new[] { 1, 10, 0, 0, 0, 0, 0 }) &&
            open.Cards.Skip(2).SequenceEqual(new[] { cards[1], cards[4], cards[0], cards[3], cards[5] }),
            "Expanding one folder lost order or showed duplicate pages.");
        var filtered = CombatLayout.Build(cards.Skip(3).ToList(), Folder, expanded);
        Program.Require(filtered.Headers.SequenceEqual(new[] { 10, 0, 0, 0 }) && filtered.Counts[10] == 1 &&
            filtered.Cards[1] == cards[4] && cards.Count == 6, "Filtering changed the inventory or left empty folders.");
    }

    private static void KeyPageGroups()
    {
        var first = new UIStoryKeyData(1, UIStoryLine.Chapter1);
        var second = new UIStoryKeyData(1, UIStoryLine.Chapter1);
        var keys = new List<UIStoryKeyData> { first, second };
        var a = new BookModel();
        var b = new BookModel();
        var c = new BookModel();
        var d = new BookModel();
        var groups = new Dictionary<UIStoryKeyData, List<BookModel>>
        {
            [first] = new List<BookModel> { a, b, c },
            [second] = new List<BookModel> { d }
        };
        int Folder(BookModel book) => book == c ? 0 : book == b ? 1 : 10;
        Program.Require(KeyPages.Group(keys, groups, Folder) && keys.Count == 3 && groups.Count == 3 &&
            ((KeyPages.FolderKey)keys[0]).Number == 1 && ((KeyPages.FolderKey)keys[1]).Number == 10 &&
            groups[keys[0]].Single() == b && groups[keys[1]].SequenceEqual(new[] { a, d }) &&
            keys[2] == first && groups[first].Single() == c && !groups.ContainsKey(second) &&
            !KeyPages.Group(keys, groups, Folder), "Key Page grouping lost copies or left duplicate or empty rows.");
    }
}
