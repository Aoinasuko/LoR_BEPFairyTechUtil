using HarmonyLib;
using Mod;
using UI;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PackageChecks")]

namespace BEPFTU.ReceptionList
{
    public sealed class Entry : ModInitializer
    {
        private const string PackageId = "bep.fairytechutil.receptionlist";

        public override void OnInitializeMod()
        {
            var mods = Singleton<ModContentManager>.Instance;
            HiddenReceptions.Reload(mods.GetAllMods(), mods.AddWarningLog);
            if (!Harmony.HasAnyPatches(PackageId))
                new Harmony(PackageId).PatchAll(typeof(Entry).Assembly);
        }
    }

    [HarmonyPatch(typeof(UIInvitationPanel), nameof(UIInvitationPanel.OnOpen))]
    internal static class InvitationOpenPatch
    {
        private static void Postfix(UIInvitationPanel __instance)
        {
            ReceptionListView.Attach(__instance);
        }
    }

    [HarmonyPatch(typeof(UIInvitationPanel), nameof(UIInvitationPanel.OnCancel))]
    internal static class InvitationCancelPatch
    {
        private static bool Prefix(UIInvitationPanel __instance)
        {
            return !ReceptionListView.TryClose(__instance);
        }
    }
}
