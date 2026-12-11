using HarmonyLib;

namespace InscribedReceptions
{
    public sealed class Entry : ModInitializer
    {
        public const string PackageId = "bep.inscribedreceptions";
        internal const string PatchId = BEPFTU.Base.ModPaths.PackageId + ".pageappendreception";
        internal static string ModDirectory { get; private set; }
        internal static string Text(string key, string fallback)
        {
            return TextDataModel.textDic.TryGetValue(PackageId + "." + key, out var value) ? value : fallback;
        }

        public override void OnInitializeMod()
        {
            ModDirectory = BEPFTU.Base.ModPaths.ModRoot;
            ChallengeRecord.Load();
            if (!Harmony.HasAnyPatches(PatchId))
                new Harmony(PatchId).PatchAll(typeof(Entry).Assembly);
        }

    }
}
