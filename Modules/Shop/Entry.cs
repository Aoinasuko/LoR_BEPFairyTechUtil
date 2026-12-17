using System;
using HarmonyLib;
using Mod;
using UI;
using UnityEngine;

namespace BEPLibraryShop
{
    public sealed class Entry : ModInitializer
    {
        public const string PackageId = "bep.libraryshop";
        internal const string PatchId = BEPFTU.Base.ModPaths.PackageId + ".shop";
        internal static bool Ready { get; private set; }

        public override void OnInitializeMod()
        {
            if (Ready) return;
            var manager = Singleton<ModContentManager>.Instance;
            try
            {
                ShopSettings.Load();
                ShopCatalog.Reload();
                if (!Harmony.HasAnyPatches(PatchId))
                    new Harmony(PatchId).PatchAll(typeof(Entry).Assembly);
                AccessoryBattle.Initialize();
                CombatPageCapacity.RaiseDefaultLimits(ItemXmlDataList.instance.GetCardList());
                BEPFTU.Base.SparringEquipment.Current = new SparringAccessories();
                BEPFTU.Base.ExplorationServices.DepositAndSave = ShopEconomy.DepositExplorationPoints;
                Ready = true;
                Debug.Log("[B.E.P LibraryShop] Loaded " + PackageId);
            }
            catch (Exception e)
            {
                Ready = false;
                new Harmony(PatchId).UnpatchSelf();
                manager.AddErrorLog("[B.E.P LibraryShop] " + e);
            }
        }
    }

    public static class ExMenuActions
    {
        public static bool IsAvailable() => Entry.Ready && UI.UIController.Instance != null
            && UI.UIController.Instance.CurrentUIPhase == UIPhase.Sephirah && !ShopWindow.IsOpen;

        public static void OpenShop()
        {
            if (IsAvailable()) ShopWindow.Show();
        }
    }
}
