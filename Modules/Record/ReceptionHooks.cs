using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UI;
using GameUI = UI.UIController;

namespace BEPFTU.Record
{
    internal static class ReceptionHooks
    {
        // Keep one session across waves and floor changes, even after a disk-space abort.
        private enum Phase { Idle, Reception, Result }
        private static Phase phase;
        private static ResultButton save;

        [HarmonyPatch(typeof(UIBattleSettingPanel), nameof(UIBattleSettingPanel.OnClickBattleStart))]
        private static class StartReception
        {
            private static void Postfix(UIBattleSettingPanel __instance, bool __runOriginal)
            {
                // A tutorial or a loadout restriction can reject the click. For an accepted
                // invitation the panel closes synchronously, before the first transition frame.
                if (!__runOriginal || phase != Phase.Idle || __instance.IsActivated) return;
                if (Singleton<StageController>.Instance.stageType != StageType.Invitation) return;
                phase = Phase.Reception;
                Recorder.Start();
            }
        }

        [HarmonyPatch(typeof(UIBattleResultPanel), nameof(UIBattleResultPanel.OnOpen))]
        private static class EnterResult
        {
            private static void Prefix()
            {
                if (phase != Phase.Reception) return;
                phase = Phase.Result;
                Recorder.StopForResult();
            }

            private static void Postfix(UIBattleResultPanel __instance)
            {
                if (phase == Phase.Result && !save && (Recorder.CanSave || !string.IsNullOrEmpty(Recorder.Notice)))
                    save = ResultButton.Show(__instance);
            }
        }

        private static void Leave()
        {
            if (phase == Phase.Idle) return;
            phase = Phase.Idle;
            if (save) save.Close();
            save = null;
            Recorder.Discard();
        }

        [HarmonyPatch]
        private static class ExitReception
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(GameUI), nameof(GameUI.OnClickGameEnd));
                yield return AccessTools.Method(typeof(GameSceneManager), nameof(GameSceneManager.ActivateTitleScene));
                yield return AccessTools.Method(typeof(StageController), "InitCommon");
            }

            private static void Prefix() => Leave();
        }

        [HarmonyPatch(typeof(GameUI), nameof(GameUI.OnUIPhaseTransition))]
        private static class ReturnToLibrary
        {
            private static void Prefix(UIPhase next)
            {
                // Includes backing out of preparation after a completed wave.
                if (next != UIPhase.BattleSetting && next != UIPhase.BattleResult && next != UIPhase.DUMMY)
                    Leave();
            }
        }

        [HarmonyPatch(typeof(StageController), "EndBattlePhase_invitation")]
        private static class SkipResult
        {
            private static void Postfix(StageController __instance)
            {
                // Certain finales go straight to a story or credits without ever showing 閉幕.
                if (phase == Phase.Reception && __instance.battleState == StageController.BattleState.None)
                    Leave();
            }
        }
    }
}
