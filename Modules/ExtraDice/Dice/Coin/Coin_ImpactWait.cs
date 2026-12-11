using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace BEPKeywordSet
{
    internal static class Coin_ImpactWait
    {
        // The normal and one-sided managers resolve the entire page into a log.
        // Rencounter plays that log later. Hold its timer at the visible roll.
        [HarmonyPatch]
        private static class Patch_Progress
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(RencounterManager), "Update");
                // Fast playback enters these states directly in the same Update that
                // revealed the enemy or librarian result. Both are retried by Update.
                yield return AccessTools.Method(typeof(RencounterManager), "WaitLibrarian");
                yield return AccessTools.Method(typeof(RencounterManager), "PrintActivatedAbility");
                // Area combat uses live rolls: stopping this tick also postpones the
                // attack effect, GiveDamage and all hit callbacks until after the punch.
                yield return AccessTools.Method(typeof(BattleFarAreaPlayManager), nameof(BattleFarAreaPlayManager.FixedUpdate));
            }

            private static bool Prefix() => !Coin_ScoreHud.IsResonanceImpactPending;
        }

        // The focus UI starts its attack coroutine from a one-shot animation event.
        // Keep the event, and resume the same native attack once the number settles.
        [HarmonyPatch(typeof(ActionManager), "DoActions")]
        private static class Patch_FocusAttack
        {
            private static void Postfix(ref IEnumerator __result)
            {
                if (Coin_ScoreHud.IsResonanceImpactPending) __result = AfterImpact(__result);
            }
        }

        private static IEnumerator AfterImpact(IEnumerator attack)
        {
            try
            {
                while (Coin_ScoreHud.IsResonanceImpactPending) yield return null;
                while (attack.MoveNext()) yield return attack.Current;
            }
            finally { (attack as IDisposable)?.Dispose(); }
        }
    }
}
