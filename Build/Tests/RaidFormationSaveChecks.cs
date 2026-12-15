using System;
using System.IO;
using System.Reflection;
using GameSave;

internal static class RaidFormationSaveChecks
{
    private const string RaidLegacy = "bep.bepraidbattle.progress.v1";
    private const string Revision = "bep.fairytechutil.raid.revision.v1";
    private const string FormationLegacy = "bep.savebattleformation.slots.v1";
    private const string Profile = "bep.fairytechutil.formations.profile.v1";
    private const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;

    private static object Call(Type type, string method, params object[] args) =>
        type.GetMethod(method, Static).Invoke(null, args);

    private static void ExpectFailure(Action action)
    {
        try { action(); }
        catch (TargetInvocationException e) when (e.InnerException is IOException || e.InnerException is InvalidDataException)
        {
            return;
        }
        throw new InvalidDataException("An unavailable save location or damaged file was accepted.");
    }

    private static SaveData Library()
    {
        var data = new SaveData();
        var storage = new SaveData();
        storage.AddData("unrelated", new SaveData(99));
        data.AddData("customStorage", storage);
        return data;
    }

    internal static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "BEPFTU-Saves-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string blocked = Path.Combine(root, "blocked");
            File.WriteAllText(blocked, "Not a directory");
            CheckRaid(root, blocked);
            CheckFormation(root, blocked);
            Console.WriteLine("PASS Raid and BattleFormation migration, reference-only saves, backup recovery and rollback.");
        }
        finally { Directory.Delete(root, true); }
    }

    private static void CheckRaid(string root, string blocked)
    {
        var raid = Assembly.Load("BEPFTU.Raid").GetType("BEPRaidBattle.RaidProgress", true);
        var old = Library();
        string id = Guid.NewGuid().ToString("N");
        string xml = "<RaidProgress version='1' profile='" + id + "'><Clear packageId='mod' stageId='1'/></RaidProgress>";
        old.GetData("customStorage").AddData(RaidLegacy, new SaveData(xml));
        string legacyFile = Path.Combine(root, id + ".xml");
        File.WriteAllText(legacyFile, xml.Replace("stageId='1'", "stageId='2'"));
        Call(raid, "Load", old, root);
        bool Cleared(int stage) => (bool)Call(raid, "IsCleared", new LorId("mod", stage));
        Program.Require(Cleared(1) && Cleared(2), "Legacy raid progress was not merged.");

        var failed = Library();
        ExpectFailure(() => Call(raid, "Save", failed, blocked));
        Program.Require(failed.GetData("customStorage").GetData(RaidLegacy)?.GetStringSelf() == xml,
            "Failed raid migration lost its embedded source.");
        var first = old.Copy();
        Call(raid, "Save", first, root);
        var storage = first.GetData("customStorage");
        string digest = storage.GetData(Revision)?.GetStringSelf();
        Program.Require(digest?.Length == 64 && storage.GetData(RaidLegacy) == null && storage.GetInt("unrelated") == 99,
            "Raid migration did not leave just the revision in native storage.");
        string path = Path.Combine(root, digest);
        Call(raid, "Record", new LorId("mod", 3));
        var second = Library();
        Call(raid, "Save", second, root);
        File.WriteAllText(legacyFile, xml.Replace("stageId='1'", "stageId='4'"));
        File.WriteAllText(path + ".xml", "broken");
        Call(raid, "Load", first, root);
        Program.Require(Cleared(1) && Cleared(2) && !Cleared(3) && !Cleared(4), "A raid backup picked up later progress.");
        Call(raid, "Save", new SaveData(), root);
        Program.Require(File.ReadAllText(path + ".xml") == File.ReadAllText(path + ".bak"), "Raid backup did not repair the primary.");
        Call(raid, "Load", second, root);
        Program.Require(Cleared(3) && !Cleared(4), "New raid progress did not round-trip.");

        File.Delete(path + ".xml");
        File.Delete(path + ".bak");
        ExpectFailure(() => Call(raid, "Load", first, root));
        var preserved = Library();
        Call(raid, "Record", new LorId("mod", 5));
        Call(raid, "Save", preserved, root);
        Program.Require(!Cleared(5) && preserved.GetData("customStorage").GetData(Revision)?.GetStringSelf() == digest,
            "An unavailable raid revision was replaced.");
        Call(raid, "Load", new SaveData(), root);
        storage.AddData(RaidLegacy, new SaveData(""));
        Call(raid, "Save", first, root);
        Program.Require(storage.GetDictionarySelf().Count == 1 && storage.GetInt("unrelated") == 99,
            "A new library inherited stale raid data.");
    }

    private static void CheckFormation(string root, string blocked)
    {
        var store = Assembly.Load("BEPFTU.BattleFormation").GetType("BEPSaveBattleFormation.FormationStore", true);
        var old = Library();
        var slots = new SaveData();
        const string xml = "<FormationPreset><Name>old</Name><Members><MemberPreset /></Members></FormationPreset>";
        slots.AddData("0", new SaveData(xml));
        slots.AddData("99", new SaveData(xml.Replace("old", "new")));
        old.GetData("customStorage").AddData(FormationLegacy, slots);
        Call(store, "Load", old);
        ExpectFailure(() => Call(store, "Migrate", blocked));
        var failed = Library();
        Call(store, "Save", failed);
        Program.Require(failed.GetData("customStorage").GetData(FormationLegacy)?.GetData("0")?.GetStringSelf() == xml,
            "Failed formation migration discarded a preset.");
        Call(store, "Migrate", root);
        var saved = old.Copy();
        Call(store, "Save", saved);
        var storage = saved.GetData("customStorage");
        string id = storage.GetData(Profile)?.GetStringSelf();
        Program.Require(Guid.TryParseExact(id, "N", out _) && storage.GetData(FormationLegacy) == null &&
            storage.GetInt("unrelated") == 99, "Formation migration did not leave just the profile in native storage.");

        string path = Path.Combine(root, "Slot1", id, "0.xml");
        File.Delete(Path.ChangeExtension(path, ".bak"));
        Call(store, "Load", saved);
        Call(store, "Migrate", root);
        File.WriteAllText(path, "broken");
        Call(store, "Load", saved);
        object Get(int index) => Call(store, "Get", index, root);
        string Name(object value) => (string)value.GetType().GetField("Name").GetValue(value);
        Program.Require(Name(Get(0)) == "old" && Name(Get(99)) == "new", "Formation backup did not restore a damaged slot.");
        var preset = Get(99);
        var undo = (Action)Call(store, "Put", 0, preset, root);
        Program.Require(Name(Get(0)) == "new", "Formation replacement was not saved.");
        undo();
        Program.Require(Name(Get(0)) == "old", "Formation rollback failed to restore its backup.");
        Call(store, "Put", 0, preset, root);
        old.GetData("customStorage").AddData(Profile, new SaveData(id));
        Call(store, "Load", old);
        Call(store, "Migrate", root);
        Program.Require(Name(Get(0)) == "new", "Embedded formation data overwrote a newer external preset.");
        slots.AddData("100", new SaveData(xml));
        Call(store, "Load", old);
        ExpectFailure(() => Call(store, "Migrate", root));
        Program.Require(Name(Get(0)) == "new", "One invalid formation slot hid the other presets.");

        var blank = Library();
        blank.GetData("customStorage").AddData(Profile, new SaveData(""));
        blank.GetData("customStorage").AddData(FormationLegacy, new SaveData(SaveDataType.Dictionary));
        Call(store, "Load", blank);
        var cancelFirst = (Action)Call(store, "Put", 0, preset, root);
        cancelFirst();
        Call(store, "Save", old);
        Program.Require(Get(0) == null && old.GetData("customStorage").GetDictionarySelf().Count == 1 &&
            old.GetData("customStorage").GetInt("unrelated") == 99, "Empty or rolled-back formations left a native key.");
    }
}
