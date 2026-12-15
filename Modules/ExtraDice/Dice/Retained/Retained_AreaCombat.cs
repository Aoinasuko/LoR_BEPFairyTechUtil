using HarmonyLib;

namespace BEPKeywordSet
{
    [HarmonyPatch(typeof(BattleFarAreaPlayManager), nameof(BattleFarAreaPlayManager.StartFarAreaPlay))]
    internal static class Retained_AreaCombat
    {
        private static void Postfix(BattleFarAreaPlayManager __instance, BattlePlayingCardDataInUnitModel card)
        {
            // The attacker's printed dice can earn retention. A mass attack does
            // not deploy either side's reserve or turn its defense check into a clash.
            if (__instance.isRunning) BEPExtraDice_Retained.Begin(card, deployReserve: false);
        }
    }
}
