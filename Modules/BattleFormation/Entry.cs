using HarmonyLib;
using UI;

namespace BEPSaveBattleFormation
{
    public sealed class Entry : ModInitializer
    {
        internal const string PackageId = "bep.savebattleformation";
        internal static string ModDirectory { get; private set; }

        public override void OnInitializeMod()
        {
            ModDirectory = BEPFTU.Base.ModPaths.ModRoot;
            const string patchId = "bep.fairytechutil.battleformation";
            if (!Harmony.HasAnyPatches(patchId))
                new Harmony(patchId).PatchAll(typeof(Entry).Assembly);
        }
    }

    public static class ExMenuActions
    {
        public static bool IsAvailable()
        {
            return Entry.ModDirectory != null && UI.UIController.Instance &&
                UI.UIController.Instance.CurrentUIPhase == UIPhase.Sephirah && !FormationMenu.IsOpen;
        }

        public static void Open()
        {
            if (IsAvailable()) FormationMenu.Open();
        }
    }
}
