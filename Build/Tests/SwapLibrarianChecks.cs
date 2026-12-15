using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BEPFTU.SwapLibrarian;
using HarmonyLib;

internal static class SwapLibrarianChecks
{
    internal static LibraryFloorModel Floor(SephirahType id)
    {
        var floor = new LibraryFloorModel();
        AccessTools.Field(typeof(LibraryFloorModel), "_sephirah").SetValue(floor, id);
        var units = (List<UnitDataModel>)AccessTools.Field(typeof(LibraryFloorModel), "_unitDataList").GetValue(floor);
        // Native constructors generate random faces through Unity. Leave the last slot locked.
        for (int i = 0; i < 4; i++)
        {
            var unit = (UnitDataModel)FormatterServices.GetUninitializedObject(typeof(UnitDataModel));
            unit.isSephirah = i == 0;
            var book = new BookModel(new BookXmlInfo { _id = (int)id + (i == 0 ? 0 : 10) });
            book.SetBasicBookOwner(unit);
            var face = (UnitCustomizingData)FormatterServices.GetUninitializedObject(typeof(UnitCustomizingData));
            face.specialCustomID = book.BookId;
            AccessTools.Field(typeof(UnitDataModel), "_ownerSephirah").SetValue(unit, id);
            AccessTools.Field(typeof(UnitDataModel), "_defaultBook").SetValue(unit, book);
            AccessTools.Field(typeof(UnitDataModel), "_customizeData").SetValue(unit, face);
            units.Add(unit);
        }
        floor.SetOpenedUnitCount(3);
        return floor;
    }

    internal static void Run()
    {
        var first = Floor(SephirahType.Malkuth);
        var second = Floor(SephirahType.Yesod);
        var source = first.GetUnitDataList()[1];
        var target = second.GetUnitDataList()[1];
        int saves = 0;
        bool Save() { saves++; return true; }
        Program.Require(!LibrarianSwap.Exchange(first, 1, first, 1, Save) &&
            !LibrarianSwap.Exchange(first, 0, second, 2, Save) && !LibrarianSwap.Exchange(first, 1, second, 0, Save) &&
            !LibrarianSwap.Exchange(first, -1, second, 2, Save) && !LibrarianSwap.Exchange(first, 1, second, 3, Save) &&
            saves == 0, "Self, patron, invalid and locked slots must not trigger a save.");

        var neighbor = first.GetUnitDataList()[2];
        Program.Require(LibrarianSwap.Exchange(first, 1, first, 2, Save) && first.GetUnitDataList()[1] == neighbor &&
            first.GetUnitDataList()[2] == source && saves == 1, "Same-floor swap did not persist both positions.");

        var starter = source.defaultBook;
        var equipped = new BookModel(new BookXmlInfo { _id = 200001 });
        equipped.SetOwner(source);
        AccessTools.Field(typeof(UnitDataModel), "_bookItem").SetValue(source, equipped);
        source.workshopSkin = "Swap test";
        source.customizeData.frontHairID = 17;
        var special = new LorId("swap.test", 42);
        target.customizeData.specialCustomID = special;
        bool InPlace(LibraryFloorModel home, LibraryFloorModel away) =>
            first.GetUnitDataList()[2] == (home == first ? source : target) &&
            second.GetUnitDataList()[1] == (home == second ? source : target) &&
            source.OwnerSephirah == home.Sephirah && target.OwnerSephirah == away.Sephirah &&
            source.defaultBook == starter && starter.basicBookOwner == source && starter.BookId.id == 10 + (int)home.Sephirah &&
            target.defaultBook.BookId.id == 10 + (int)away.Sephirah && source.customizeData.specialCustomID == starter.BookId &&
            target.customizeData.specialCustomID == special && source.workshopSkin == "Swap test" &&
            source.customizeData.frontHairID == 17 && source.bookItem == equipped && equipped.owner == source;
        bool attempted = false;
        Program.Require(!LibrarianSwap.Exchange(first, 2, second, 1, () => { attempted = InPlace(second, first); return false; }) &&
            attempted && InPlace(first, second),
            "Failed save did not restore the original positions, ownership and appearance.");
        Program.Require(LibrarianSwap.Exchange(first, 2, second, 1, () => InPlace(second, first) && Save()) &&
            InPlace(second, first) && saves == 2, "Cross-floor swap lost a librarian, customization or equipment.");
        Console.WriteLine("PASS assistant librarian exchanges, protected slots, appearance, equipment and rollback.");
    }
}
