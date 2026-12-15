using HarmonyLib;
using UnityEngine;

namespace BEPPageAppend
{
    public sealed class Entry : ModInitializer
    {
        // Kept for generated LorIds and the revision stored in existing game saves.
        public const string PackageId = BEPFTU.Base.PageProtection.AppendId;
        internal const string PatchId = BEPFTU.Base.ModPaths.PackageId + ".pageappend";
        internal const string LegacyPackageId = BEPFTU.Base.PageProtection.LegacyAppendId;
        public static string ModDirectory { get; private set; }

        public override void OnInitializeMod()
        {
            ModDirectory = BEPFTU.Base.ModPaths.ModRoot;
            BEPKeywordSet.BattleFeatureHooks.InscribedKeywords = Effects.GetInscribedKeywords;
            if (!Harmony.HasAnyPatches(PatchId))
                new Harmony(PatchId).PatchAll(typeof(Entry).Assembly);
            L10n.Initialize();
            Sidecar.Translate = L10n.Get;
            Sidecar.Trace = (stage, method) => CreationSaveLog.Attempt?.Stage(stage, typeof(Sidecar), method);
            BEPFTU.Base.PageProtection.IsRegistered = CompositionStore.IsRegistered;
            BEPFTU.Base.SparringPages.Current = new SparringPageProvider();
            BEPFTU.Base.BattleSymbolServices.ExtendedBonusRequired = ExtendedAttribution.BonusRequired;
            Debug.Log("[PageAppend] Loaded Page Inscription.");
        }
    }
}
