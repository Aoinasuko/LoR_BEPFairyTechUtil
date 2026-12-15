using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Xml;
using BEPFTU.Base;
using BEPFTU.CustomBattleSymbol;
using HarmonyLib;

internal static class SymbolRewardChecks
{
    private const string Package = "symbols.rewards";
    private static readonly LorId Played = new LorId(Package, 1);
    private static readonly LorId Won = new LorId(Package, 2);
    private static readonly LorId Scripted = new LorId(Package, 3);
    private static Action onClear;

    internal static void Run()
    {
        var patches = new Harmony("bep.fairytechutil.tests.symbolrewards");
        var singleton = AccessTools.Field(typeof(Singleton<StageController>), "_instance");
        var library = AccessTools.Field(typeof(LibraryModel), "_instance");
        var previous = singleton.GetValue(null);
        var previousLibrary = library.GetValue(null);
        try
        {
            RegisterRewards();
            singleton.SetValue(null, FormatterServices.GetUninitializedObject(typeof(StageController)));
            library.SetValue(null, null);
            patches.CreateClassProcessor(typeof(ReceptionRewards.Finish)).Patch();
            patches.CreateClassProcessor(typeof(ReceptionRewards.CollectionCount)).Patch();
            patches.CreateClassProcessor(AccessTools.Inner(typeof(ReceptionRewards), "Distribute")).Patch();
            // Run the real GameOver hooks around the native used-floor and gift loops.
            // Skip Unity's UI checks, achievement conditions, story changes and disk save.
            patches.Patch(AccessTools.Method(typeof(UnitDataModel), nameof(UnitDataModel.IsLockUnit)),
                prefix: new HarmonyMethod(typeof(SymbolRewardChecks), nameof(Lock)));
            patches.Patch(AccessTools.Method(typeof(UnitHistoryModel), nameof(UnitHistoryModel.TryAddNewGifts)),
                prefix: new HarmonyMethod(typeof(SymbolRewardChecks), nameof(NativeGifts)));
            patches.Patch(AccessTools.Method(typeof(StageController), nameof(StageController.GameOver)),
                prefix: new HarmonyMethod(typeof(SymbolRewardChecks), nameof(ResultPass)) { priority = Priority.Last });
            CheckDefeat();
            CheckVictory();
            CheckScope();
        }
        finally
        {
            patches.UnpatchSelf();
            onClear = null;
            singleton.SetValue(null, previous);
            library.SetValue(null, previousLibrary);
        }
        Console.WriteLine("PASS battle symbol XML and scripted rewards, result hooks, floor participation and cancellations.");
    }

    private static bool Lock(UnitDataModel __instance, ref bool __result)
    {
        __result = __instance.forceItemChangeLock;
        return false;
    }

    private static bool NativeGifts(UnitDataModel ____self, ref List<GiftModel> __result)
    {
        __result = new List<GiftModel>();
        var gift = new GiftModel(new GiftXmlInfo { id = 17 });
        if (____self.isSephirah && ____self.giftInventory.AddGift(gift)) __result.Add(gift);
        return false;
    }

    private static bool ResultPass(StageController __instance, bool iswin)
    {
        __instance.battleState = StageController.BattleState.None;
        if (iswin) onClear?.Invoke();
        __instance.GetStageModel().ApplyLibrarianGiftGain();
        return false;
    }

    private static void RegisterRewards()
    {
        SymbolDefinition Read(int id, string rules)
        {
            var doc = new XmlDocument { XmlResolver = null };
            doc.LoadXml($"<Symbol id='{id}' position='Eye'><Name>Reward</Name>{rules}</Symbol>");
            var gifts = new[] { new GiftXmlInfo { id = 15, Position = GiftPosition.Eye, Resource = "eye" } };
            return Catalog.Read(Package, doc.DocumentElement, gifts, _ => null, "en", null);
        }
        Program.Require(Catalog.Register(Read(1, "<Reward stageId='7351'/><Reward packageId='@origin' stageId='7352'/>")) &&
            Catalog.Register(Read(2, "<Reward stageId='7351' requireVictory='true'/><Reward packageId='other.mod' stageId='7352' requireVictory='false'/>")) &&
            Catalog.Register(Read(3, "")), "Could not register test rewards.");
        foreach (var invalid in new[] { "<Reward stageId='0'/>", "<Reward stageId='1' requireVictory='sometimes'/>",
            "<Reward stageId='1' packageId=''/>", "<Reward stageId='1' victory='true'/>",
            "<Reward stageId='1'/><Reward packageId='symbols.rewards' stageId='1'/>" })
        {
            try { Read(4, invalid); }
            catch (Exception error) when (error is InvalidDataException || error is FormatException) { continue; }
            throw new InvalidDataException("Invalid reward accepted: " + invalid);
        }
    }

    private static StageController Begin(string package = Package, int id = 7351, StageType type = StageType.Invitation)
    {
        var controller = Singleton<StageController>.Instance;
        var stage = new StageModel();
        AccessTools.Field(typeof(StageModel), "_classInfo").SetValue(stage,
            new StageClassInfo { workshopID = package, _id = id, stageType = type });
        AccessTools.Field(typeof(StageController), "_stageModel").SetValue(controller, stage);
        AccessTools.Field(typeof(StageController), "_stageType").SetValue(controller, type);
        controller.battleState = StageController.BattleState.Battle;
        return controller;
    }

    private static UnitBattleDataModel Join(StageController controller, SephirahType floor = SephirahType.Malkuth)
    {
        var stage = controller.GetStageModel();
        var team = stage.GetFloor(floor);
        if (team == null)
        {
            team = new StageLibraryFloorModel { _floorModel = new LibraryFloorModel() };
            AccessTools.Field(typeof(LibraryFloorModel), "_sephirah").SetValue(team._floorModel, floor);
            stage.floorList.Add(team);
            stage.OnStartWaveBattle(floor);
        }
        var data = (UnitDataModel)FormatterServices.GetUninitializedObject(typeof(UnitDataModel));
        data.giftInventory = new GiftInventory(data);
        AccessTools.Field(typeof(UnitDataModel), "_history").SetValue(data, new UnitHistoryModel(data));
        var unit = (UnitBattleDataModel)FormatterServices.GetUninitializedObject(typeof(UnitBattleDataModel));
        unit.unitData = data;
        unit.gainGifts = new List<GiftModel>();
        unit.enterTheBattle = true;
        team.GetUnitBattleDataList().Add(unit);
        return unit;
    }

    private static void Expect(UnitBattleDataModel unit, params LorId[] ids)
    {
        var results = unit.gainGifts.Where(g => Catalog.Find(g) != null).ToList();
        Program.Require(results.Count == ids.Length && ids.All(id => results.Any(g => Catalog.Find(g).Id == id)) &&
            results.All(unit.unitData.giftInventory.GetUnequippedList().Contains),
            "Unexpected result gifts or inventory entries. Expected " + string.Join(", ", ids.Select(id => id.ToString())));
    }

    private static void CheckDefeat()
    {
        var controller = Begin();
        var first = Join(controller);
        first.unitData.isSephirah = true;
        var other = Join(controller, SephirahType.Yesod);
        var bench = Join(controller);
        bench.enterTheBattle = false;
        var locked = Join(controller);
        locked.unitData.forceItemChangeLock = true;
        var actor = new BattleUnitModel(0) { faction = Faction.Enemy };
        AccessTools.Field(typeof(BattleUnitModel), "_unitData").SetValue(actor, first);
        Program.Require(!BattleSymbols.TryQueueReward(actor, Scripted) && !BattleSymbols.TryQueueReward(bench, Scripted) &&
            !BattleSymbols.TryQueueReward(locked, Scripted) && !BattleSymbols.TryQueueReward(other, LorId.None),
            "Invalid recipient or unknown symbol accepted.");
        actor.faction = Faction.Player;
        Program.Require(BattleSymbols.TryQueueReward(actor, Scripted, true) && !BattleSymbols.TryQueueReward(first, Scripted, true) &&
            BattleSymbols.TryQueueReward(first, Scripted) && !BattleSymbols.TryQueueReward(actor, Scripted) &&
            BattleSymbols.TryQueueReward(first, Played) && BattleSymbols.TryQueueReward(other, Scripted, true) &&
            !BattleSymbols.HasSymbol(actor, Scripted) && first.gainGifts.Count == 0,
            "Queued rewards were immediate, duplicated or failed to relax a win requirement.");
        first.isDead = true;
        controller.battleState = StageController.BattleState.None;
        controller.GameOver(false);
        Expect(first, Played, Scripted);
        Expect(other, Played);
        Expect(bench);
        Expect(locked);
        Program.Require(ReceptionRewards.CollectionCount.NativeGifts(first.unitData.giftInventory).Single().ClassInfo.id == 17 &&
            first.unitData.giftInventory.GetGifts().Count == 3, "Custom rewards changed the base game collection count.");
        Program.Require(first.gainGifts.Count == 3 && first.gainGifts[0].ClassInfo.id == 17 &&
            !BattleSymbols.HasSymbol(other.unitData, Scripted), "Lost the vanilla gift or ignored victory gating.");
    }

    private static void CheckVictory()
    {
        var controller = Begin();
        var owner = Join(controller);
        var partner = Join(controller);
        Program.Require(BattleSymbols.TryGrant(owner.unitData, Played) && !BattleSymbols.TryQueueReward(owner, Played) &&
            BattleSymbols.TryQueueReward(owner, Scripted, true), "Already owned reward accepted or script queue failed.");
        onClear = () => Program.Require(BattleSymbols.TryQueueReward(partner, Scripted, true),
            "The OnStageClear reward window closed too early.");
        controller.battleState = StageController.BattleState.None;
        controller.GameOver(true);
        onClear = null;
        Expect(owner, Won, Scripted);
        Expect(partner, Played, Won, Scripted);
        var late = Join(controller);
        controller.GetStageModel().ApplyLibrarianGiftGain();
        Expect(late);
        Program.Require(!BattleSymbols.TryQueueReward(late, Scripted), "A completed stage still accepted rewards.");
    }

    private static void CheckScope()
    {
        var previous = Join(Begin());
        foreach (var back in new[] { false, true })
        {
            var controller = Begin();
            var unit = Join(controller);
            Program.Require(!BattleSymbols.TryQueueReward(previous, Scripted) && BattleSymbols.TryQueueReward(unit, Scripted),
                "Reward requests used the stage ID instead of the current roster.");
            if (back) controller.battleState = StageController.BattleState.None;
            controller.GameOver(false, back);
            Expect(unit);
            controller.GameOver(false);
            Expect(unit, Played);
        }
        void Automatic(string package, int stage, params LorId[] expected)
        {
            var controller = Begin(package, stage);
            var unit = Join(controller);
            controller.battleState = StageController.BattleState.None;
            controller.GameOver(false);
            Expect(unit, expected);
        }
        Automatic("other.mod", 7351);
        Automatic(Package, 7352);
        Automatic("", 7352, Played);
        Automatic("other.mod", 7352, Won);

        void Disabled(StageController controller)
        {
            var unit = Join(controller);
            Program.Require(!BattleSymbols.TryQueueReward(unit, Scripted), "A non-reception accepted a reward.");
            controller.battleState = StageController.BattleState.None;
            controller.GameOver(true);
            Expect(unit);
        }
        Disabled(Begin(type: StageType.Creature));
        Disabled(Begin(ModPaths.PackageId + ".simulationbattle"));
        var active = AccessTools.Property(typeof(ExplorationServices), nameof(ExplorationServices.Active));
        var before = ExplorationServices.Active;
        active.SetValue(null, true);
        try { Disabled(Begin()); }
        finally { active.SetValue(null, before); }
    }
}
