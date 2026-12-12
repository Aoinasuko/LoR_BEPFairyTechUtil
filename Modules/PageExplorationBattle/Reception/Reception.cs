using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UI;
using UnityEngine;
using GameUI = UI.UIController;

namespace BEPFTU.PageExplorationBattle
{
    internal static class Reception
    {
        private static StageClassInfo stage;
        private static StageClassInfo previousStage;
        private static List<UnitDataModel> guests;
        private static PageResult result;

        internal static bool Active => stage != null;

        internal static void Start(int danger, bool boss, List<UnitDataModel> opponents)
        {
            if (!Exploration.Active || Active) throw new InvalidOperationException("探索の接待を開始できません。");
            var count = ExplorationGenerator.GuestCount(danger);
            if (opponents == null || (boss ? opponents.Count != 3 : opponents.Count < count.Min || opponents.Count > count.Max))
                throw new ArgumentException("ゲストの人数が正しくありません。", nameof(opponents));

            var ui = GameUI.Instance;
            previousStage = ui.CurrentStageInfo;
            guests = opponents;
            stage = new StageClassInfo
            {
                workshopID = ExplorationGenerator.PackageId, _id = danger,
                stageName = "ページ探索バトル・" + Exploration.DangerName(danger) + (boss ? "  BOSS" : ""),
                stageType = StageType.Invitation, chapter = danger, floorNum = 1,
                _storyType = "Chapter" + danger,
                waveList = { new StageWaveInfo { availableNumber = guests.Count } }
            };
            try
            {
                ui.PrepareBattle(stage, new List<DropBookXmlInfo>());
            }
            catch
            {
                // Exploration.Start owns failed generation and preparation cleanup.
                Release();
                throw;
            }
        }

        [HarmonyPatch(typeof(StageController), nameof(StageController.StartBattle))]
        private static class BattleEntry
        {
            private static void Postfix(StageController __instance)
            {
                if (Active && __instance.GetStageModel()?.ClassInfo == stage &&
                    __instance.battleState == StageController.BattleState.Battle) Exploration.BattleStarted();
            }
        }

        private static void Release()
        {
            var controller = Singleton<StageController>.Instance;
            if (controller.GetStageModel()?.ClassInfo == stage)
                controller.battleState = StageController.BattleState.None;
            var ui = GameUI.Instance;
            if (ui != null && ui.CurrentStageInfo == stage) ui.SetStageInfo(previousStage);
            stage = previousStage = null;
            guests = null;
            try { result?.Dispose(); }
            catch (Exception error) { Debug.LogError("[BEPFTU.PageExplorationBattle] " + error); }
            result = null;
        }

        private static void End()
        {
            if (!Active) return;
            Release();
            Exploration.EndBattle();
        }

        // Add the actual generated deck instances before Init binds the enemy emotion team.
        // No guest IDs or stages need to be added to the campaign's invitation catalog.
        [HarmonyPatch(typeof(StageWaveModel), nameof(StageWaveModel.Init))]
        private static class PrepareGuests
        {
            private static void Prefix(StageWaveModel __instance, StageModel __0)
            {
                if (!Active || __0.ClassInfo != stage) return;
                foreach (var guest in guests)
                {
                    var data = new UnitBattleDataModel(__0, guest) { IsAddedBattle = true };
                    data.Init();
                    __instance.UnitList.Add(data);
                }
            }
        }

        [HarmonyPatch(typeof(StageClassInfoList), nameof(StageClassInfoList.GetData), typeof(LorId))]
        private static class StageLookup
        {
            private static bool Prefix(LorId id, ref StageClassInfo __result)
            {
                if (!Active || id != stage.id) return true;
                __result = stage;
                return false;
            }
        }

        [HarmonyPatch]
        private static class NoCampaignProgress
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(PlatformManager), nameof(PlatformManager.UnlockAchievement));
                yield return AccessTools.Method(typeof(StageController), nameof(StageController.OnEnemyDropBookForAdded));
                yield return AccessTools.Method(typeof(StageController), "BonusRewardWithPopup");
            }

            private static bool Prefix() => !Active;
        }

        // The surrounding invitation routine still opens the ordinary results screen.
        // Running GameOver itself would grant gifts and write a campaign stage clear.
        [HarmonyPatch(typeof(StageController), nameof(StageController.GameOver))]
        private static class GameOver
        {
            private static bool Prefix(StageController __instance, bool isbackbutton)
            {
                if (!Active) return true;
                __instance.battleState = StageController.BattleState.None;
                if (isbackbutton) End();
                return false;
            }
        }

        [HarmonyPatch(typeof(UIBattleResultLeftPanel), nameof(UIBattleResultLeftPanel.SetData))]
        private static class ShowPages
        {
            private static bool Prefix(TestBattleResultData resultdata, UILoseBookPanel ___loseBookPanel,
                GameObject ___getBookListTitlePanel, UIResultRewardDropBookList ___dropBookListPanel,
                UIDropPageList ___rewardCardlistPanel, RectTransform ___rect_GetListRoot,
                RectTransform ___rect_AddedGetListRoot)
            {
                if (!Active || resultdata?.stagemodelInBattle?.ClassInfo != stage) return true;
                if (result == null) result = new PageResult(resultdata.iswin);
                ___loseBookPanel.gameObject.SetActive(false);
                ___dropBookListPanel.gameObject.SetActive(false);
                ___rect_AddedGetListRoot.gameObject.SetActive(false);
                result.Show(___getBookListTitlePanel, ___rect_GetListRoot, ___rewardCardlistPanel);
                return false;
            }
        }

        [HarmonyPatch]
        private static class ReturnToLibrary
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(GameUI), nameof(GameUI.BackBattlePrepare));
                yield return AccessTools.Method(typeof(GameUI), nameof(GameUI.OnClickGameEnd));
            }

            private static bool Prefix(GameUI __instance)
            {
                if (!Active) return true;
                __instance.CallUIPhase(UIPhase.Sephirah);
                if (__instance.CurrentUIPhase == UIPhase.Sephirah) End();
                return false;
            }
        }

        [HarmonyPatch(typeof(GameUI), nameof(GameUI.OnUIPhaseTransition))]
        private static class LeaveReception
        {
            private static void Prefix(UIPhase prev, UIPhase next, Stack<UIPhase> ____uiPhaseStack)
            {
                if (!Active || (prev != UIPhase.BattleSetting && prev != UIPhase.BattleResult)) return;
                if (next != UIPhase.Sephirah && next != UIPhase.Sepiroth && next != UIPhase.Invitation) return;
                // CallUIPhase pushes the destination after this callback. Back must not
                // reopen a preparation screen after its temporary pages are released.
                ____uiPhaseStack.Clear();
                End();
            }
        }

        [HarmonyPatch(typeof(StageController), "InitCommon")]
        private static class AnotherStage
        {
            private static void Prefix(StageClassInfo __0)
            {
                if (__0 != stage) End();
            }
        }

        [HarmonyPatch(typeof(GameSceneManager), nameof(GameSceneManager.ActivateTitleScene))]
        private static class ReturnToTitle
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix() => End();
        }
    }
}
