using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace BEPRaidBattle
{
    internal static class PageAppendDeployment
    {
        private static bool connected;

        // Connect on entering a raid, after enabled mods have loaded in either order.
        internal static void Connect()
        {
            if (connected) return;
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BEPFTU.PageAppend");
            var api = assembly?.GetType("BEPPageAppend.PageInscriptionApi");
            var method = api?.GetMethod("GetDeploymentLibrarians", new[] { typeof(StageController) });
            if (method == null || method.ReturnType != typeof(IEnumerable<UnitDataModel>)) return;
            new Harmony(Entry.PatchId).Patch(method, prefix: new HarmonyMethod(typeof(PageAppendDeployment), nameof(RaidRoster)));
            connected = true;
        }

        private static bool RaidRoster(StageController controller, ref IEnumerable<UnitDataModel> __result)
        {
            if (!RaidBattle.IsActiveStage(controller)) return true;
            // Both floors are deployed automatically, even before the native slot
            // selection and the main floor's borrowed-member list are populated.
            __result = RaidBattle.Roster(RaidBattle.Main).Concat(RaidBattle.Roster(RaidBattle.Sub))
                .Where(member => !member.isDead).Select(member => member.unitData).ToList();
            return false;
        }
    }
}
