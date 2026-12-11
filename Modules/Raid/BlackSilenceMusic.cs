using HarmonyLib;

namespace BEPRaidBattle
{
    [HarmonyPatch(typeof(BattleSoundManager), "IsBlackSilenceBattle")]
    internal static class BlackSilenceMusic
    {
        private static void Postfix(ref bool __result)
        {
            if (__result) return;
            var controller = Singleton<StageController>.Instance;
            if (controller.EnemyStageManager?.GetType() != typeof(EnemyTeamStageManager_BlackSilence)) return;

            // The native music guard recognizes only invitation 60003. Let the same
            // phase manager keep control of the score when its reception has a mod ID.
            var info = controller.GetStageModel()?.ClassInfo;
            if (info == null) return;
            __result = RaidBattle.Active || SampleInvitations.IsBundledSample(info, 3) ||
                (info._id == 3 && SampleInvitations.IsLegacySample(info.workshopID, info._id));
        }
    }
}
