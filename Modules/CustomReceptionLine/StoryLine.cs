using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Xml;
using DeviceOfHermes.Resource;
using HarmonyLib;
using Mod;
using UI;
using UnityEngine;

namespace BEPFTU.CustomReceptionLine
{
    public sealed class Entry : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string owner = "bep.fairytechutil.customreceptionline";
            if (!Harmony.HasAnyPatches(owner)) new Harmony(owner).PatchAll(typeof(Entry).Assembly);
        }
    }

    internal sealed class StoryNode
    {
        internal int First, Count;
        internal Vector2 Position;
        internal string UnlockHint;
        internal LorId[] Required;
    }

    internal sealed class StoryLine
    {
        private static List<StoryLine> catalog;
        private static StoryLine returnLine;
        private static StageClearInfoListModel returnLibrary;
        private static StageModel battle;
        private static bool preparing, victoryRecorded;
        private readonly List<LorId> stages = new List<LorId>();
        internal readonly List<StoryNode> Nodes = new List<StoryNode>();
        internal string Id, Title, Description, StartCaption;
        internal int Grade;
        internal Vector2 ButtonOffset;
        internal float ButtonSize;
        internal int LastStartedStageIndex = -1;
        private string buttonPath, emblemPath;
        private LorId unlockBook, restoreClear;
        private LorId[] required;
        private Sprite buttonSprite, emblemSprite;

        internal static IEnumerable<StoryLine> Catalog
        {
            get
            {
                if (catalog == null) catalog = ReadCatalog();
                return catalog;
            }
        }

        private static List<StoryLine> ReadCatalog()
        {
            var result = new List<StoryLine>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var mod in Singleton<ModContentManager>.Instance.GetAllMods().Where(m => m.activated))
            {
                string dir = mod.dirInfo.FullName;
                string path = Path.Combine(dir, "BEPFTU.CustomReceptionLine", "StoryLines.xml");
                if (!File.Exists(path)) continue;
                try
                {
                    var document = new XmlDocument { XmlResolver = null };
                    var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                    using (var reader = XmlReader.Create(path, settings)) document.Load(reader);
                    var root = document.DocumentElement;
                    if (root?.Name != "StoryLines" || root.GetAttributeNode("version")?.Value != "1")
                        throw new InvalidDataException("Expected <StoryLines version=\"1\">.");
                    foreach (var element in root.SelectNodes("Line").OfType<XmlElement>())
                    {
                        try
                        {
                            var line = Parse(element, mod.invInfo.workshopInfo.uniqueId, dir);
                            if (!keys.Add(line.Id)) throw new InvalidDataException("Duplicate line ID.");
                            result.Add(line);
                        }
                        catch (Exception error) { Debug.LogWarning("[BEPFTU.CustomReceptionLine] " + path + ", " + element.GetAttribute("id") + " - " + error.Message); }
                    }
                }
                catch (Exception error) { Debug.LogWarning("[BEPFTU.CustomReceptionLine] " + path + " - " + error.Message); }
            }
            return result;
        }

        internal static StoryLine Parse(XmlElement row, string package, string root)
        {
            string key = row.GetAttributeNode("id")?.Value;
            if (string.IsNullOrWhiteSpace(key)) throw new InvalidDataException("Line requires an id.");
            var button = row["Button"] ?? throw new InvalidDataException("Line requires a Button.");
            var line = new StoryLine
            {
                Id = package + "/" + key,
                Title = row.GetAttributeNode("title")?.Value ?? key,
                Description = row.GetAttributeNode("description")?.Value,
                StartCaption = row.GetAttributeNode("start")?.Value,
                Grade = button.HasAttribute("chapter") ? XmlConvert.ToInt32(button.GetAttribute("chapter")) : 2,
                ButtonOffset = new Vector2(Number(button, "x", -277), Number(button, "y", 0)),
                ButtonSize = Number(button, "size", 73.33f),
                buttonPath = ImagePath(root, button.GetAttributeNode("icon")?.Value),
                emblemPath = ImagePath(root, row.GetAttributeNode("emblem")?.Value),
                required = ReadRequired(row, package)
            };
            if (line.Grade < 1 || line.Grade > 7 || line.ButtonSize <= 0)
                throw new InvalidDataException("Button chapter must be 1–7 and size must be positive.");

            var book = row["UnlockBook"];
            if (book != null)
            {
                line.unlockBook = ReadId(book, package);
                if (book.HasAttribute("restoreAfterClear"))
                    line.restoreClear = ReadId(book, package, "restoreAfterClear");
            }
            foreach (var item in row.SelectNodes("Node").OfType<XmlElement>())
            {
                var ids = item.SelectNodes("Stage").OfType<XmlElement>().Select(stage => ReadId(stage, package)).ToList();
                if (ids.Count == 0 || ids.Distinct().Count() != ids.Count || ids.Any(line.stages.Contains))
                    throw new InvalidDataException("Each node needs stages with distinct IDs throughout the line.");
                line.Nodes.Add(new StoryNode
                {
                    First = line.stages.Count, Count = ids.Count,
                    Position = new Vector2(Number(item, "x", 0), Number(item, "y", (line.Nodes.Count + 1) * 325)),
                    Required = ReadRequired(item, package), UnlockHint = item.GetAttributeNode("hint")?.Value
                });
                line.stages.AddRange(ids);
            }
            if (line.Nodes.Count == 0) throw new InvalidDataException("Line requires at least one Node.");
            return line;
        }

        private static float Number(XmlElement element, string field, float fallback)
        {
            var attr = element.GetAttributeNode(field);
            if (attr == null) return fallback;
            if (float.TryParse(attr.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
                && !float.IsInfinity(n) && !float.IsNaN(n)) return n;
            throw new InvalidDataException("Invalid number in " + attr);
        }

        private static string ImagePath(string root, string relative)
        {
            if (string.IsNullOrEmpty(relative)) return null;
            var path = Path.GetFullPath(Path.Combine(root, relative));
            if (Path.IsPathRooted(relative) || !path.StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Image must be inside the authoring mod.");
            return path;
        }

        private static LorId[] ReadRequired(XmlElement element, string package) =>
            element.SelectNodes("RequireClear").OfType<XmlElement>().Select(n => ReadId(n, package)).ToArray();

        private static LorId ReadId(XmlElement element, string package, string attr = "id")
        {
            if (!int.TryParse(element.GetAttribute(attr), NumberStyles.None, CultureInfo.InvariantCulture, out int id))
                throw new InvalidDataException("Invalid " + attr + " on " + element.Name);
            return LorId.MakeLorId(new LorIdXml(element.GetAttributeNode("Pid")?.Value ?? "", id), package);
        }

        internal static string Localize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text[0] == '@' ? TextDataModel.GetText(text.Substring(1)) : text;
        }

        internal static string Caption(string jp, string en) => TextDataModel.CurrentLanguage == "jp" ? jp : en;

        private static Sprite SpriteAt(string path, ref Sprite cache)
        {
            if (cache == null && path != null && File.Exists(path)) cache = Artwork.CreateSprite(path);
            return cache;
        }

        internal Sprite ButtonIcon => SpriteAt(buttonPath, ref buttonSprite);
        internal Sprite Emblem => SpriteAt(emblemPath, ref emblemSprite);
        internal StageClassInfo GetStage(int index) => Singleton<StageClassInfoList>.Instance.GetData(stages[index]);
        internal bool Contains(StageClassInfo stage) => stage != null && stages.Contains(stage.id);
        internal int IndexOf(StageClassInfo stage) => stages.IndexOf(stage.id);
        internal IEnumerable<StageClassInfo> PlayableStages() => Enumerable.Range(0, stages.Count).Where(CanPlayStage).Select(GetStage);

        internal bool CanRender(int levels, out string error)
        {
            if (Nodes.Any(n => n.Count > levels)) error = "A node exceeds the " + levels + " native stage slots.";
            else
            {
                var missing = stages.FirstOrDefault(id => Singleton<StageClassInfoList>.Instance.GetData(id) == null);
                error = missing == null ? null : "Missing StageInfo " + missing;
            }
            return error == null;
        }

        private bool RequirementMet(LorId id)
        {
            // Another mod may use this same stage in its own line. Only stages listed
            // on this map have local clears; external prerequisites are regular wins.
            if (stages.Contains(id)) return StorySave.Current.Count(Id, id) > 0;
            return LibraryModel.Instance.ClearInfo.GetClearCount(id) > 0;
        }
        internal bool HasCleared(int index) => StorySave.Current?.Count(Id, stages[index]) > 0;
        internal bool IsNodeVisible(int first) => first == 0 || HasCleared(first - 1);

        internal bool IsUnlocked
        {
            get
            {
                var progress = StorySave.Current;
                if (progress == null || !required.All(RequirementMet)) return false;
                if (unlockBook == null || progress.Unlocked(Id)) return true;
                if (Singleton<DropBookInventoryModel>.Instance.GetBookCount(unlockBook) <= 0 &&
                    (restoreClear == null || !RequirementMet(restoreClear))) return false;
                progress.Unlock(Id);
                return true;
            }
        }

        [HarmonyPatch(typeof(DropBookInventoryModel), nameof(DropBookInventoryModel.AddBook), typeof(LorId), typeof(int))]
        private static class RecordUnlock
        {
            private static void Postfix(LorId bookId, int num)
            {
                if (num <= 0) return;
                foreach (var line in Catalog)
                    if (line.unlockBook != null && line.unlockBook.Equals(bookId))
                        StorySave.Current?.Unlock(line.Id);
            }
        }

        internal bool CanPlayStage(int index)
        {
            if (index < 0 || index >= stages.Count || !IsUnlocked) return false;
            var node = Nodes.Find(n => index >= n.First && index < n.First + n.Count);
            return IsNodeVisible(node.First) && node.Required.All(RequirementMet) && (index == node.First || HasCleared(index - 1));
        }

        internal void StartReception(int index)
        {
            var ui = UI.UIController.Instance;
            if (!CanPlayStage(index) || ui.CurrentUIPhase != UIPhase.Invitation ||
                Singleton<StageController>.Instance.battleState != StageController.BattleState.None) return;
            var stage = GetStage(index);
            if (stage == null) return;
            UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Invite);
            var intro = HasCleared(index) ? stage.GetStartStory() : null;
            if (intro != null) ui.OpenStory(intro, Prepare);
            else Prepare();

            void Prepare()
            {
                LastStartedStageIndex = index;
                returnLine = this;
                returnLibrary = LibraryModel.Instance.ClearInfo;
                preparing = true;
                victoryRecorded = false;
                try
                {
                    ui.PrepareBattle(stage, new List<DropBookXmlInfo>());
                    battle = Singleton<StageController>.Instance.GetStageModel();
                }
                catch { ResetBattle(); throw; }
                finally { preparing = false; }
            }
        }

        private static bool IsCurrentStage(StageClearInfoListModel history, LorId id)
        {
            return returnLine != null && history == returnLibrary &&
                returnLine.stages[returnLine.LastStartedStageIndex].Equals(id) &&
                (preparing || battle != null && battle == Singleton<StageController>.Instance.GetStageModel());
        }

        // Vanilla calls AddClearCount from LibraryModel.OnClearStage on victory. Count a
        // story run exactly once in its own line and leave victories in regular invitations alone.
        [HarmonyPatch(typeof(StageClearInfoListModel), nameof(StageClearInfoListModel.AddClearCount), typeof(LorId))]
        private static class CountVictory
        {
            private static bool Prefix(StageClearInfoListModel __instance, LorId stageId, ref int __result)
            {
                if (!IsCurrentStage(__instance, stageId)) return true;
                var progress = StorySave.Current;
                __result = victoryRecorded ? progress.Count(returnLine.Id, stageId) : progress.Record(returnLine.Id, stageId);
                victoryRecorded = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(StageClearInfoListModel), nameof(StageClearInfoListModel.ResetClearCount), typeof(LorId))]
        private static class RetainOrdinaryHistory
        {
            private static bool Prefix(StageClearInfoListModel __instance, LorId stageId) => !IsCurrentStage(__instance, stageId);
        }

        // Only the two native cutscene selectors need the active story count. The regular
        // map and other callers of GetClearCount continue to see their normal progress.
        [HarmonyPatch]
        private static class CutsceneCounts
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UI.UIController), nameof(UI.UIController.PrepareBattle));
                yield return AccessTools.Method(typeof(UI.UIController), nameof(UI.UIController.OnClickGameEnd));
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var get = AccessTools.Method(typeof(StageClearInfoListModel), nameof(StageClearInfoListModel.GetClearCount), new[] { typeof(LorId) });
                var read = AccessTools.Method(typeof(CutsceneCounts), nameof(Read));
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(get))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = read;
                    }
                    yield return instruction;
                }
            }

            private static int Read(StageClearInfoListModel history, LorId stageId) =>
                IsCurrentStage(history, stageId) ? StorySave.Current.Count(returnLine.Id, stageId) : history.GetClearCount(stageId);
        }

        [HarmonyPatch(typeof(UI.UIController), nameof(UI.UIController.OnClickGameEnd))]
        private static class ReplayEnding
        {
            private static readonly Action<UI.UIController> ReturnFromStory = AccessTools.MethodDelegate<Action<UI.UIController>>(
                AccessTools.DeclaredMethod(typeof(UI.UIController), "ReturnFromEndStory"));

            private static bool Prefix(UI.UIController __instance)
            {
                var stage = Singleton<StageController>.Instance.GetStageModel()?.ClassInfo;
                if (stage == null || !IsCurrentStage(LibraryModel.Instance.ClearInfo, stage.id) ||
                    StorySave.Current.Count(returnLine.Id, stage.id) <= 1) return true;
                var result = __instance.GetUIPanel(UIPanelType.BattleResult) as UIBattleResultPanel;
                var story = stage.GetEndStory();
                if (result?.GetResultData()?.iswin != true || story == null) return true;
                __instance.OpenStory(story, () => ReturnFromStory(__instance));
                return false;
            }
        }

        internal static StoryLine TakeReturn()
        {
            var resume = returnLibrary == LibraryModel.Instance.ClearInfo ? returnLine : null;
            ResetBattle();
            return resume;
        }

        internal static void ResetBattle()
        {
            returnLine = null;
            returnLibrary = null;
            battle = null;
            preparing = false;
            victoryRecorded = false;
        }
    }
}
