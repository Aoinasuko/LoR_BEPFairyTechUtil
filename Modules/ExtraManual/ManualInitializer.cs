using HarmonyLib;

namespace BEPExMenu
{
    public sealed class ManualInitializer : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string patchId = "bep.fairytechutil.extramanual";
            if (Harmony.HasAnyPatches(patchId)) return;
            ManualCatalog.Reset();
            new Harmony(patchId).PatchAll(typeof(ManualInitializer).Assembly);
        }
    }
}
