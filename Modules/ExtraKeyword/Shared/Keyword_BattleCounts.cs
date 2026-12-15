using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPKeywordSet
{
    internal sealed class Keyword_BattleCounts
    {
        internal static readonly Keyword_BattleCounts Incinerations = new Keyword_BattleCounts();
        internal static readonly Keyword_BattleCounts Evolutions = new Keyword_BattleCounts();

        private static readonly AccessTools.FieldRef<StageController, int> RoundEndStep =
            typeof(StageController).FieldRefAccess<int>("_roundEndDetailPhase");

        private static int SceneNumber(StageController stage)
        {
            // Ruina increments RoundTurn in step 4, before it calls OnRoundEndTheLast.
            bool ending = stage.Phase == StageController.StagePhase.RoundEndPhase ||
                stage.Phase == StageController.StagePhase.RoundEndPhase_two;
            return ending && RoundEndStep(stage) == 4 ? stage.RoundTurn - 1 : stage.RoundTurn;
        }

        private sealed class Keyword_Tally
        {
            private StageWaveHistory lastWave;
            private int waveNumber, round;
            private int sceneCount, waveCount, receptionCount;

            // A different floor can start a new Act against the same numbered enemy wave.
            private bool SameWave(StageController stage) =>
                lastWave == stage.waveHistory && waveNumber == stage.CurrentWave;

            internal void Record(StageController stage)
            {
                bool sameWave = SameWave(stage);
                int scene = SceneNumber(stage);
                sceneCount = sameWave && round == scene ? sceneCount + 1 : 1;
                waveCount = sameWave ? waveCount + 1 : 1;
                receptionCount++;
                lastWave = stage.waveHistory;
                waveNumber = stage.CurrentWave;
                round = scene;
            }

            internal int Get(StageController stage, Keyword_CountPeriod period)
            {
                if (period == Keyword_CountPeriod.Reception) return receptionCount;
                if (!SameWave(stage)) return 0;
                if (period == Keyword_CountPeriod.Wave) return waveCount;
                return period == Keyword_CountPeriod.Scene && round == SceneNumber(stage) ? sceneCount : 0;
            }
        }

        private sealed class Keyword_Reception
        {
            internal readonly Keyword_Tally All = new Keyword_Tally();
            internal readonly ConditionalWeakTable<object, Keyword_Tally> Units = new ConditionalWeakTable<object, Keyword_Tally>();
        }

        private readonly ConditionalWeakTable<StageModel, Keyword_Reception> receptions = new ConditionalWeakTable<StageModel, Keyword_Reception>();

        // Ruina rebuilds BattleUnitModel between Acts and reuses the character's UnitBattleDataModel.
        private static object Character(BattleUnitModel unit) => (object)unit.UnitData ?? unit;

        internal void Record(BattleUnitModel owner)
        {
            var stage = Singleton<StageController>.Instance;
            var model = stage.GetStageModel();
            if (owner == null || model == null) return;
            var reception = receptions.GetOrCreateValue(model);
            reception.Units.GetOrCreateValue(Character(owner)).Record(stage);
            reception.All.Record(stage);
        }

        internal int Get(BattleUnitModel unit, Keyword_CountPeriod period, Keyword_CountScope scope)
        {
            var stage = Singleton<StageController>.Instance;
            var model = stage.GetStageModel();
            if (model == null || !receptions.TryGetValue(model, out var reception)) return 0;
            if (scope == Keyword_CountScope.All) return reception.All.Get(stage, period);
            return scope == Keyword_CountScope.Self && unit != null && reception.Units.TryGetValue(Character(unit), out var tally)
                ? tally.Get(stage, period) : 0;
        }

        // EndBattle is called between Acts too. Keep totals through the final rewards and
        // OnStageClear callbacks, then release them when the game finishes the reception.
        [HarmonyPatch]
        private static class Patch_EndReception
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(StageController), nameof(StageController.GameOver));
                yield return AccessTools.DeclaredMethod(typeof(StageController), "EndBattlePhase_creature");
            }

            private static void Postfix(StageController __instance)
            {
                var model = __instance.GetStageModel();
                if (__instance.battleState != StageController.BattleState.None || model == null) return;
                Incinerations.receptions.Remove(model);
                Evolutions.receptions.Remove(model);
            }
        }
    }
}
