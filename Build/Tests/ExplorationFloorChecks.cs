using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BEPFTU.Base;
using BEPFTU.PageExplorationBattle;
using HarmonyLib;
using Workshop;

internal static class ExplorationFloorChecks
{
    private const SephirahType ExtraFloor = (SephirahType)12;
    private const string Package = "Daat Floor Mod";
    private const string Skin = "Daat Nug";

    internal static void Run(Harmony harmony)
    {
        CheckSave();
        // Model a floor mod installed before exploration. Do not run the real
        // initializer, which creates Unity objects and opens campaign stories.
        harmony.Patch(AccessTools.Method(typeof(UI.UIFloorPanel), nameof(UI.UIFloorPanel.CheckOpenFloor)),
            prefix: new HarmonyMethod(typeof(ExplorationFloorChecks), nameof(OpenFloor)));
        harmony.Patch(AccessTools.Method(typeof(UnitDataModel), nameof(UnitDataModel.IsChangeItemLock)),
            postfix: new HarmonyMethod(typeof(ExplorationFloorChecks), nameof(LockPatron)));
        foreach (var patch in new[] { "StarterAppearance", "PatronEquipment", "CampaignFloorUnlock" })
            harmony.CreateClassProcessor(AccessTools.Inner(typeof(Isolation), patch)).Patch();
        CheckSession();
        System.Console.WriteLine("PASS additional floors, mixed roster saves, equipment, skin resolution and campaign isolation.");
    }

    private static void CheckSave()
    {
        var data = new ExplorationData { Version = 1 };
        var random = new System.Random(412);
        foreach (var floor in new[] { SephirahType.Keter, ExtraFloor, (SephirahType)1201 })
        for (int i = 0; i < 5; i++)
            data.Roster.Add(new Librarian { Floor = floor, Index = i, Default = new KeyPage {
                Page = ExplorationGenerator.Starter(random, data.NextId), Deck = { -1 } } });
        var guest = ExplorationGenerator.Create(3, random, data.NextId);
        data.Award(new[] { guest }, 3, false, out _, out _);
        data.Roster[5].Equipped = guest.Book.Id;
        data.Roster[6].Default.Deck.Add(guest.Deck[0]);
        data.Books.Single().Deck.Add(guest.Deck[1]);
        var bytes = ExplorationSave.Encode(data);
        using (var archive = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress))
        using (var reader = new StreamReader(archive))
        {
            var xml = reader.ReadToEnd();
            Program.Require(xml.Contains("Floor=\"Keter\"") && xml.Contains("Floor=\"12\""),
                "Expected legacy floor names and numeric custom floor IDs.");
        }
        var loaded = ExplorationSave.Decode(bytes);
        loaded.ReleaseMissingFloors(new HashSet<SephirahType>(data.Roster.Select(r => r.Floor)));
        Program.Require(loaded.Roster.Select(r => (r.Floor, r.Index)).SequenceEqual(data.Roster.Select(r => (r.Floor, r.Index))) &&
            loaded.Roster[5].Equipped == guest.Book.Id && loaded.Loose().Values.Sum() == 7 &&
            bytes.SequenceEqual(ExplorationSave.Encode(loaded)), "Lost a custom floor or its equipment on reload.");

        loaded.ReleaseMissingFloors(new HashSet<SephirahType> { SephirahType.Keter });
        loaded.Roster[0].Equipped = guest.Book.Id;
        loaded.Validate();
        Program.Require(loaded.Roster[5].Equipped == 0 && loaded.Roster[6].Default.Deck.SequenceEqual(new[] { -1 }) &&
            loaded.Books.Single().Deck.Single() == guest.Deck[1] && loaded.Loose().Values.Sum() == 8 &&
            loaded.TotalCards == 9, "Disabling a floor mod lost or duplicated a page.");
    }

    private static int stories;
    private static bool OpenFloor() { stories++; return false; }
    private static void LockPatron(UnitDataModel __instance, ref bool __result)
    {
        if (__instance.OwnerSephirah == ExtraFloor && __instance.isSephirah) __result = true;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckSession()
    {
        var loader = new CustomizingBookSkinLoader();
        var appearance = new WorkshopSkinData { dataName = Skin };
        loader.AddBookSkinData(Package, new List<WorkshopSkinData> { appearance });
        var session = (LibrarySession)FormatterServices.GetUninitializedObject(typeof(LibrarySession));
        AccessTools.Field(typeof(LibrarySession), nameof(LibrarySession.SkinSources))
            .SetValue(session, new Dictionary<string, string>());
        var home = ExplorationGenerator.Starter(new System.Random(1), () => 1).ToXml();
        // A model with skin candidates invokes Unity's native RNG in its constructor.
        home.CharacterSkin.Clear();
        var starter = new BookModel(home);
        session.CopyStarterSkin(home, new BookXmlInfo { workshopID = Package, skinType = "Custom", CharacterSkin = { Skin } });
        var patron = (UnitDataModel)FormatterServices.GetUninitializedObject(typeof(UnitDataModel));
        patron.isSephirah = true;
        AccessTools.Field(typeof(UnitDataModel), "_ownerSephirah").SetValue(patron, ExtraFloor);
        AccessTools.Field(typeof(UnitDataModel), "_defaultBook").SetValue(patron, starter);
        var panel = (UI.UIFloorPanel)FormatterServices.GetUninitializedObject(typeof(UI.UIFloorPanel));
        // Exercise the actual patched call site without opening any Unity UI.
        var open = PatchProcessor.GetCurrentInstructions(AccessTools.Method(typeof(UI.UIFloorPanel), nameof(UI.UIFloorPanel.OnOpen)));
        var check = AccessTools.Method(AccessTools.Inner(typeof(Isolation), "CampaignFloorUnlock"), "CheckCampaignFloor");
        Program.Require(open.Count(i => i.Calls(check)) == 1 &&
            !open.Any(i => i.Calls(AccessTools.Method(typeof(UI.UIFloorPanel), nameof(UI.UIFloorPanel.CheckOpenFloor)))),
            "The floor panel can still run campaign unlocks directly.");
        var current = AccessTools.Property(typeof(Exploration), nameof(Exploration.Session));
        var active = AccessTools.Property(typeof(ExplorationServices), nameof(ExplorationServices.Active));
        try
        {
            current.SetValue(null, session);
            foreach (bool exploring in new[] { false, true, false })
            {
                active.SetValue(null, exploring);
                var book = patron.defaultBook;
                var skin = loader.GetWorkshopBookSkinData(book.BookId.packageId, book.ClassInfo.CharacterSkin.Single());
                Program.Require(home.skinType == "Custom" && book.BookId.packageId == ExplorationGenerator.PackageId &&
                    (exploring ? skin == appearance : skin == null) &&
                    loader.GetWorkshopBookSkinData(Package, Skin) == appearance &&
                    loader.GetWorkshopBookSkinData("other", Skin) == null, "Wrong skin package or session.");
                Program.Require(patron.IsChangeItemLock() == !exploring, "Incorrect patron equipment lock.");
                patron.forceItemChangeLock = true;
                Program.Require(patron.IsChangeItemLock(), "A forced equipment lock was removed.");
                patron.forceItemChangeLock = false;
                stories = 0;
                check.Invoke(null, new object[] { panel });
                Program.Require(stories == (exploring ? 0 : 1), "Floor story triggered in the wrong library.");
            }
        }
        finally
        {
            active.SetValue(null, false);
            current.SetValue(null, null);
        }
    }
}
