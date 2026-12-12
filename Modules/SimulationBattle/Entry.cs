using System;
using BEPFTU.Base;
using UI;
using HarmonyLib;
using Mod;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    public sealed class Entry : ModInitializer
    {
        internal const string PatchId = SparringEquipment.StagePackage;
        internal static bool Ready { get; private set; }

        public override void OnInitializeMod()
        {
            if (Ready) return;
            try
            {
                if (!Harmony.HasAnyPatches(PatchId))
                    new Harmony(PatchId).PatchAll(typeof(Entry).Assembly);
                Ready = true;
                Debug.Log("[BEPFTU.SimulationBattle] Ready");
            }
            catch (Exception ex)
            {
                Ready = false;
                new Harmony(PatchId).UnpatchSelf();
                Singleton<ModContentManager>.Instance.AddErrorLog("[BEPFTU.SimulationBattle] " + ex);
            }
        }
    }

    public static class MenuActions
    {
        public static bool IsAvailable() => Entry.Ready && UI.UIController.Instance != null
            && UI.UIController.Instance.CurrentUIPhase == UIPhase.Sephirah
            && LibraryModel.Instance.PlayHistory.Start_TheBlueReverberationPrimaryBattle != 1;

        public static void Open()
        {
            if (IsAvailable())
                FloorPicker.Open();
        }
    }
}
