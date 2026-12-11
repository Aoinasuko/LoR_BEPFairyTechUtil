using BEPFTU.Base;
using HarmonyLib;

using UnityEngine;

namespace BEPExMenu
{
    public sealed class Entry : ModInitializer
    {
        public const string PackageId = "bep.exmenu";
        internal static string ModDirectory { get; private set; }

        public override void OnInitializeMod()
        {
            ModDirectory = ModPaths.ModRoot;
            MenuCatalog.Reset();
            ModImage.Reset();
            if (!Harmony.HasAnyPatches(ModPaths.PackageId + ".ExtraMenu"))
                new Harmony(ModPaths.PackageId + ".ExtraMenu").PatchAll(typeof(Entry).Assembly);
            Debug.Log("[B.E.P Ex Menu] Loaded BEPFTU.ExtraMenu.");
        }
    }
}
