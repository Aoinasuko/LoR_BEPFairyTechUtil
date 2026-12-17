using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UI;
using GameUI = UI.UIController;

namespace BEPRaidBattle
{
    internal static class RaidBattle
    {
        private static StageClassInfo opening;
        private static StageModel stage;
        private static List<UnitBattleDataModel> mainCrew;
        private static List<UnitBattleDataModel> subCrew;
        private static readonly List<UnitBattleDataModel> borrowed = new List<UnitBattleDataModel>();
        private static FormationModel formation;
        private static RaidRewardRules rewardRules;
        private static string raidStageName;

        internal static bool Active => stage != null && IsActiveStage(Singleton<StageController>.Instance);
        internal static bool IsActiveStage(StageController controller) => stage != null && stage == controller?.GetStageModel();
        internal static SephirahType Main { get; private set; }
        internal static SephirahType Sub { get; private set; }
        internal static bool Locked { get; private set; }

        internal static bool PerFloorRewards(bool ego) =>
            Active && (ego ? rewardRules.EgoPerFloor : rewardRules.AbnormalityPerFloor);

        internal static bool OpenSelection(RaidChoice choice)
        {
            if (choice == null || !choice.IsUnlocked) return false;
            return Open(choice.Stage, choice.Rewards, choice.StageName);
        }

        private static bool Open(StageClassInfo info, RaidRewardRules rewards, string stageName)
        {
            if (info == null || opening != null || Active) return false;
            if (rewards.RequireStageOpen && info.currentState == StoryState.Close) return false;
            if (stage != null) Reset();
            var floors = LibraryModel.Instance.GetOpenedFloorList()
                .Where(f => (info.floorOnlyList.Count == 0 || info.floorOnlyList.Contains(f.Sephirah)) &&
                            !info.exceptFloorList.Contains(f.Sephirah) &&
                            f.GetUnitDataList().Any(u => !u.IsLockUnit()))
                .Select(f => f.Sephirah).Distinct().ToList();
            if (floors.Count < 2) return false;

            var current = GameUI.Instance.CurrentSephirah;
            Main = floors.Contains(current) ? current : floors[0];
            Sub = floors.First(f => f != Main);
            opening = info;
            rewardRules = rewards;
            raidStageName = stageName;
            try
            {
                PageAppendDeployment.Connect();
                GameUI.Instance.PrepareBattle(info, new List<DropBookXmlInfo>());
                if (!Active) Reset();
                return Active;
            }
            catch
            {
                Reset();
                throw;
            }
            finally { opening = null; }
        }

        [HarmonyPatch(typeof(StageNameXmlList), nameof(StageNameXmlList.GetName), typeof(StageClassInfo))]
        private static class ReceptionName
        {
            private static void Postfix(StageClassInfo stageInfo, ref string __result)
            {
                if (raidStageName != null && (stageInfo == opening && opening != null || Active && stage.ClassInfo == stageInfo))
                    __result = raidStageName;
            }
        }

        internal static List<UnitBattleDataModel> Roster(SephirahType floor)
        {
            if (!Active) return new List<UnitBattleDataModel>();
            if (Locked && floor == Main) return new List<UnitBattleDataModel>(mainCrew);
            if (Locked && floor == Sub) return new List<UnitBattleDataModel>(subCrew);
            var data = stage.GetFloor(floor);
            if (data == null) return new List<UnitBattleDataModel>();
            return data.GetUnitBattleDataList().Where(u => !u.isLocked && !u.unitData.IsLockUnit()).Take(5).ToList();
        }

        internal static bool SelectFloors(SephirahType main, SephirahType sub)
        {
            if (!Active || Locked || main == sub) return false;
            var available = stage.GetAvailableFloorList();
            if (!available.Contains(stage.GetFloor(main)) || !available.Contains(stage.GetFloor(sub)) ||
                Roster(main).Count == 0 || Roster(sub).Count == 0) return false;
            Main = main;
            Sub = sub;
            Singleton<StageController>.Instance.SetCurrentSephirah(main);
            return true;
        }

        // Only the explicit ExMenu launch can bind a session. Inviting an identical
        // StageClassInfo through the game's ordinary invitation screen stays vanilla.
        [HarmonyPatch(typeof(StageController), nameof(StageController.InitStageByInvitation))]
        private static class BindStage
        {
            private static void Postfix(StageController __instance, StageClassInfo stage)
            {
                if (opening != stage || opening == null) return;
                RaidBattle.stage = __instance.GetStageModel();
                // The same invitation can also be played normally. Mark only this raid run.
                RaidBattle.stage.SetStageStorgeData(Entry.PatchId, true);
                __instance.SetCurrentSephirah(Main);
            }
        }

        [HarmonyPatch(typeof(StageController), "InitCommon")]
        private static class NewStage
        {
            private static void Prefix()
            {
                if (stage != null) Reset();
            }
        }

        [HarmonyPatch(typeof(StageController), nameof(StageController.StartBattle))]
        private static class Deploy
        {
            private static void Prefix(StageController __instance)
            {
                if (!Active) return;
                if (!Locked)
                {
                    mainCrew = Roster(Main);
                    subCrew = Roster(Sub);
                    formation = CreateFormation();
                    Locked = true;
                }
                __instance.SetCurrentSephirah(Main);
                var main = stage.GetFloor(Main).GetUnitBattleDataList();
                foreach (var member in main) member.IsAddedBattle = mainCrew.Contains(member);
                // Keep the very same battle-data objects so HP, death, E.G.O. and
                // experience survive scene transitions exactly as on the main floor.
                foreach (var member in subCrew)
                {
                    member.IsAddedBattle = true;
                    if (main.Contains(member)) continue;
                    main.Add(member);
                    borrowed.Add(member);
                }
                foreach (var member in mainCrew) member.IsAddedBattle = true;
            }
        }

        // The game calls this once per living unit at the start of each Scene, including Scene 1 of each Act.
        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnRoundStart_after))]
        private static class SceneEmotionCoins
        {
            private static void Postfix(BattleUnitModel __instance)
            {
                int count = rewardRules.EmotionCoinsPerScene;
                if (count == 0 || !Locked || !Active || __instance.faction != Faction.Player || __instance.IsDead()) return;

                for (int i = 0; i < count; i++)
                {
                    var type = RandomUtil.Range(0, 1) == 0 ? EmotionCoinType.Positive : EmotionCoinType.Negative;
                    __instance.emotionDetail.CreateEmotionCoin(type, 1);
                }
                // Sync the portrait's coin animation indices before any clashes earn more coins.
                SingletonBehavior<BattleManagerUI>.Instance.ui_unitListInfoSummary.GetProfileUI(__instance)?.InitEmotionCoin();
            }
        }

        private static FormationModel CreateFormation()
        {
            // The vanilla hex map spans x = -28..28, y = -24..14.
            var x = new[] { 5, 4, 7, 12, 13, 17, 19, 22, 24, 25 };
            var y = new[] { 0, -13, 12, -7, 6, -17, 0, 12, -9, 4 };
            var xml = new FormationXmlInfo { name = "B.E.P Raid", positionList = new List<FormationPositionXmlData>() };
            for (int i = 0; i < x.Length; i++)
                xml.positionList.Add(new FormationPositionXmlData
                {
                    name = (i + 1).ToString(),
                    vector = new XmlVector2 { x = x[i], y = y[i] },
                    eventList = new List<FormationPositionEventXmlData>()
                });
            var model = new FormationModel(xml);
            model.SetOwner(Main);
            return model;
        }

        [HarmonyPatch(typeof(StageLibraryFloorModel), nameof(StageLibraryFloorModel.GetFormationPosition))]
        private static class RaidPosition
        {
            private static bool Prefix(StageLibraryFloorModel __instance, int index, ref FormationPosition __result)
            {
                if (!Active || !Locked || __instance != stage.GetFloor(Main) ||
                    index < 0 || index >= formation.PostionList.Count) return true;
                __result = formation.PostionList[index];
                return false;
            }
        }

        [HarmonyPatch(typeof(StageModel), nameof(StageModel.GetAvailableFloorList))]
        private static class FixedTeam
        {
            private static void Postfix(StageModel __instance, List<StageLibraryFloorModel> __result)
            {
                if (Locked && __instance == stage)
                    __result.RemoveAll(f => f.Sephirah != Main);
            }
        }

        [HarmonyPatch(typeof(GameSceneManager), nameof(GameSceneManager.OpenBattleSettingUI))]
        private static class BetweenActs
        {
            private static void Prefix() { DetachCrew(); }
        }

        [HarmonyPatch(typeof(GameUI), nameof(GameUI.BackBattlePrepare))]
        private static class CancelPreparation
        {
            private static void Postfix()
            {
                if (Active && !Locked) Reset();
            }
        }

        [HarmonyPatch(typeof(StageController), nameof(StageController.GameOver))]
        private static class Finish
        {
            private static void Prefix(StageController __instance)
            {
                if (!Active || !Locked) return;
                // The vanilla reward/result code iterates participating floors. Restore
                // the two real lists before it distributes gifts and builds the result.
                DetachCrew();
                if (!stage.usedFloorList.Contains(Sub)) stage.usedFloorList.Add(Sub);
                if (!__instance.usedFloorList.Contains(Sub)) __instance.usedFloorList.Insert(0, Sub);
            }
            private static void Postfix() { if (Active) Reset(); }
        }

        // WinStage runs only after the final Act, before the game's normal result save.
        [HarmonyPatch(typeof(StageModel), nameof(StageModel.WinStage))]
        private static class ClearRaid
        {
            private static void Postfix(StageModel __instance)
            {
                if (Locked && __instance == stage && Active) RaidProgress.Record(__instance.ClassInfo.id);
            }
        }

        private static void DetachCrew()
        {
            if (stage == null || borrowed.Count == 0) return;
            var main = stage.GetFloor(Main).GetUnitBattleDataList();
            foreach (var unit in borrowed) main.Remove(unit);
            borrowed.Clear();
        }

        private static void Reset()
        {
            DetachCrew();
            BattleHud.Reset();
            stage = null;
            rewardRules = default;
            raidStageName = null;
            formation = null;
            mainCrew = null;
            subCrew = null;
            Locked = false;
            Main = Sub = SephirahType.None;
        }
    }
}
