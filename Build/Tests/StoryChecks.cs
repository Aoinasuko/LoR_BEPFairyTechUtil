using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Xml;

internal static class StoryChecks
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    private static object Call(object receiver, string name, params object[] args)
    {
        var type = receiver as Type ?? receiver.GetType();
        return type.GetMethod(name, Members).Invoke(receiver is Type ? null : receiver, args);
    }

    internal static void Run(string package)
    {
        var directory = Path.Combine(Path.GetTempPath(), "BEPFTU-Story-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var dll = Assembly.LoadFrom(Path.Combine(package, "Features", "CustomReceptionLine", "BEPFTU.CustomReceptionLine.dll"));
            var store = dll.GetType("BEPFTU.CustomReceptionLine.StoryProgress", true);
            var old = Activator.CreateInstance(store, true);
            var stage = new LorId("content", 101);
            const string line = "content/FairyTech";
            Program.Require(Call(old, "Save", directory, 1) == null, "Empty Story history was serialized.");
            Call(old, "Unlock", line);
            Call(old, "Record", line, stage);
            string first = (string)Call(old, "Save", directory, 1);
            Program.Require(first == (string)Call(old, "Save", directory, 1), "Unchanged Story revision churned.");
            Call(old, "Record", line, stage);
            string second = (string)Call(old, "Save", directory, 1);
            string fork = (string)Call(old, "Save", directory, 2);
            var backup = Call(store, "Load", directory, first);
            var current = Call(store, "Load", directory, second);
            Program.Require(first != second && (int)Call(backup, "Count", line, stage) == 1 &&
                (int)Call(current, "Count", line, stage) == 2 && (bool)Call(current, "Unlocked", line),
                "Saving or restoring an older Story revision lost progress.");
            Program.Require(fork.StartsWith("2.", StringComparison.Ordinal) &&
                (int)Call(Call(store, "Load", directory, fork), "Count", "another/content", stage) == 0 &&
                (int)Call(current, "Count", line, new LorId("other", 101)) == 0, "Story history leaked between slots, lines or packages.");
            string blockedFolder = Path.Combine(directory, "slot-3");
            File.WriteAllText(blockedFolder, "blocks directory creation");
            bool writeFailed = false;
            try { Call(old, "Save", directory, 3); }
            catch (TargetInvocationException ex) when (ex.InnerException is IOException) { writeFailed = true; }
            File.Delete(blockedFolder);
            var retried = (string)Call(old, "Save", directory, 3);
            Program.Require(writeFailed && (int)Call(Call(store, "Load", directory, retried), "Count", line, stage) == 2 &&
                (int)Call(Call(store, "Load", directory, first), "Count", line, stage) == 1,
                "Retry after a failed Story write lost progress or changed a published revision.");
            bool rejected = false;
            try { Call(store, "Load", directory, "../outside.xml"); }
            catch (TargetInvocationException ex) when (ex.InnerException is InvalidDataException) { rejected = true; }
            Program.Require(rejected, "Invalid Story snapshot path was accepted.");
            CheckVictory(dll, directory, stage);
            Console.WriteLine("PASS Story clear/unlock roundtrip, immutable backups, slot/line isolation and routing of story wins.");
        }
        finally { Directory.Delete(directory, true); }
    }

    private static void CheckVictory(Assembly dll, string directory, LorId stage)
    {
        var route = dll.GetType("BEPFTU.CustomReceptionLine.StoryLine", true);
        var record = route.GetNestedType("CountVictory", Members);
        var xml = new XmlDocument();
        xml.LoadXml("<Line id='FairyTech'><Button/><Node><Stage id='101'/><Stage id='102'/></Node></Line>");
        var line = Call(route, "Parse", xml.DocumentElement, "content", directory);
        var history = new StageClearInfoListModel();
        history.AddClearCount(stage);
        Program.Require(!(bool)Call(line, "HasCleared", 0) && !(bool)Call(line, "CanPlayStage", 1),
            "A native win unlocked a fresh Story line.");
        var stageModel = (StageModel)FormatterServices.GetUninitializedObject(typeof(StageModel));
        var stageController = (StageController)FormatterServices.GetUninitializedObject(typeof(StageController));
        var instance = typeof(Singleton<StageController>).GetField("_instance", Members);
        var before = instance.GetValue(null);
        instance.SetValue(null, stageController);
        try
        {
            typeof(StageController).GetField("_stageModel", Members).SetValue(stageController, stageModel);
            route.GetField("returnLibrary", Members).SetValue(null, history);
            route.GetField("returnLine", Members).SetValue(null, line);
            route.GetField("battle", Members).SetValue(null, stageModel);
            route.GetField("LastStartedStageIndex", Members).SetValue(line, 0);
            var args = new object[] { history, stage, 0 };
            Program.Require(!(bool)Call(record, "Prefix", args) && (int)args[2] == 1 && (bool)Call(line, "CanPlayStage", 1),
                "Custom victory was not recorded or next stage remained locked.");
            Program.Require(!(bool)Call(record, "Prefix", args) && (int)args[2] == 1 && history.GetClearCount(stage) == 1,
                "Repeated result handling counted a victory twice or changed native clears.");
            Call(route, "ResetBattle");
            Program.Require((bool)Call(record, "Prefix", args), "Ordinary invitations were redirected into Story.");
        }
        finally
        {
            Call(route, "ResetBattle");
            instance.SetValue(null, before);
        }
    }
}
