using HarmonyLib;
using System.Collections.Generic;
using System.Reflection.Emit;
using TMPro;
using UI;

namespace InscribedReceptions
{
    [HarmonyPatch(typeof(StageController), "EndBattle")]
    internal static class ChallengeVictory
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(StageController __instance) => ChallengeRun.CompleteWave(__instance);
    }

    [HarmonyPatch(typeof(StageController), "SetCurrentWave")]
    internal static class ChallengeNextWave
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(StageController __instance, ref int waveLevel) => ChallengeRun.Advance(__instance, ref waveLevel);
    }

    [HarmonyPatch(typeof(UIBattleSettingPanel), "SetButtonText")]
    internal static class ChallengeProgress
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(TextMeshProUGUI ___txt_WaveButtonText)
        {
            if (ChallengeRun.IsStage(Singleton<StageController>.Instance.GetStageModel()?.ClassInfo))
                ___txt_WaveButtonText.text = ChallengeRun.Score;
        }
    }

    [HarmonyPatch(typeof(StageController), "OnEnemyDropBookForAdded")]
    internal static class ChallengeBookDrop
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(StageController __instance) => !ChallengeRun.IsStage(__instance.GetStageModel()?.ClassInfo);
    }

    [HarmonyPatch(typeof(BattlePlayingCardSlotDetail), "GetMaxPlayPoint")]
    internal static class ChallengeRatLight
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(BattleUnitModel ____self, ref int __result)
        {
            // The three Rats have a native one-Light cap keyed to their book ID, even on a copied book.
            if (__result != 1 || !(____self.Book is ChallengeBook)) return;
            var id = ____self.Book.GetBookClassInfoId();
            if (id == 100001 || id == 100002 || id == 100003)
                __result = ____self.Book.GetMaxPlayPoint() + ____self.emotionDetail.MaxPlayPointAdderByLevel() +
                    ____self.MaxPlayPointAdder();
        }
    }

    [HarmonyPatch(typeof(UISetInfoSlotListSc), "SetStatsDataInEquipBook")]
    internal static class ChallengeEquipmentDisplay
    {
        [HarmonyPriority(Priority.Last)]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var original = AccessTools.Method(typeof(BookModel), nameof(BookModel.GetPassiveInfoList));
            var forDisplay = AccessTools.Method(typeof(ChallengeEquipmentDisplay), nameof(DisplayPassives));
            var code = new List<CodeInstruction>(instructions);
            foreach (var instruction in code)
            {
                if (!instruction.Calls(original)) continue;
                instruction.opcode = OpCodes.Call;
                instruction.operand = forDisplay;
            }
            return code;
        }

        private static List<BookPassiveInfo> DisplayPassives(BookModel book, bool onlyActivated)
        {
            var rows = book.GetPassiveInfoList(onlyActivated);
            // The native panel already adds its own Ranged row for every Hybrid book.
            if (book is ChallengeBook) rows.RemoveAll(row => row.passive.id == ChallengePassives.Ranged);
            return rows;
        }
    }

    [HarmonyPatch(typeof(StageController), "BonusRewardWithPopup")]
    internal static class ChallengeBonusRewards
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(LorId stageId) => stageId.packageId != Entry.PackageId || stageId.id != 1;
    }

    [HarmonyPatch(typeof(StageController), "GameOver")]
    internal static class ChallengeEnd
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(StageController __instance)
        {
            if (!ChallengeRun.IsStage(__instance.GetStageModel()?.ClassInfo)) return true;
            __instance.battleState = StageController.BattleState.None;
            ChallengeRun.Finish();
            return false;
        }
    }

    [HarmonyPatch(typeof(UIBattleResultPanel), "SetData")]
    internal static class ChallengeBattleResult
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(TestBattleResultData resultdata)
        {
            if (ChallengeRun.IsStage(resultdata?.stagemodelInBattle?.ClassInfo)) ChallengeRun.ShowResult();
        }
    }

    [HarmonyPatch(typeof(UI.UIController), "OnUIPhaseTransition")]
    internal static class ChallengeReturn
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(UIPhase prev, UIPhase next)
        {
            if (next != UIPhase.Invitation && next != UIPhase.Sephirah && next != UIPhase.Sepiroth) return;
            if (prev != UIPhase.BattleSetting && prev != UIPhase.BattleResult) return;
            BattleDecks.Clear();
            if (ChallengeRun.IsStage(Singleton<StageController>.Instance.GetStageModel()?.ClassInfo))
                ChallengeRun.ShowResult();
        }
    }
}
