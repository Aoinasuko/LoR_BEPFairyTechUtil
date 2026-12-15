using HarmonyLib;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PackageChecks")]

namespace BEPFTU.FavoriteFolder
{
    public sealed class Entry : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string id = "bep.fairytechutil.favoritefolder";
            if (!Harmony.HasAnyPatches(id)) new Harmony(id).PatchAll(typeof(Entry).Assembly);
        }
    }
}
