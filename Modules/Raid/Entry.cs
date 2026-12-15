using System;
using HarmonyLib;
using Mod;
using UI;
using UnityEngine;

namespace BEPRaidBattle
{
    public sealed class Entry : ModInitializer
    {
        public const string PackageId = "bep.bepraidbattle";
        internal const string PatchId = BEPFTU.Base.ModPaths.PackageId + ".raid";
        internal static bool Ready { get; private set; }

        public override void OnInitializeMod()
        {
            if (Ready) return;
            var mods = Singleton<ModContentManager>.Instance;
            RaidText.Initialize(BEPFTU.Base.ModPaths.ModRoot);
            try
            {
                if (!Harmony.HasAnyPatches(PatchId)) new Harmony(PatchId).PatchAll(typeof(Entry).Assembly);
                SampleInvitations.Register();
                Ready = true;
            }
            catch (Exception e)
            {
                new Harmony(PatchId).UnpatchSelf();
                mods.AddErrorLog("[B.E.P Raid Battle] " + e);
            }
        }
    }

    public static class ExMenuActions
    {
        public static bool IsAvailable() => Entry.Ready && RaidProgress.Readable && UI.UIController.Instance != null
            && UI.UIController.Instance.CurrentUIPhase == UIPhase.Sephirah
            && LibraryModel.Instance.PlayHistory.Start_TheBlueReverberationPrimaryBattle != 1;

        public static void OpenRaids()
        {
            if (IsAvailable()) RaidListWindow.Open();
        }
    }
}
