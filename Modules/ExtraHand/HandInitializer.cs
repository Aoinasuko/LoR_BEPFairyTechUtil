using HarmonyLib;

namespace BEPKeywordSet
{
    public sealed class HandInitializer : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string patchId = "bep.fairytechutil.extrahand";
            if (Harmony.HasAnyPatches(patchId)) return;
            RegisterHooks();
            ExtendedHand_Catalog.Reload();
            CardXml.ReadAll(ExtendedHand_Catalog.ReadPage);
            new Harmony(patchId).PatchAll(typeof(HandInitializer).Assembly);
        }

        internal static void RegisterHooks()
        {
            BattleFeatureHooks.HandsEnabled = true;
            BattleFeatureHooks.GetHandId = ExtendedHand_Runtime.GetHandId;
            BattleFeatureHooks.CanChoose = ExtendedHand_Runtime.CanChoose;
            BattleFeatureHooks.CanIncinerate = ExtendedHand_Runtime.CanIncinerate;
            BattleFeatureHooks.Remove = ExtendedHand_Runtime.Remove;
            BattleFeatureHooks.StoreWaiting = ExtendedHand_Runtime.MoveToRecollection;
            BattleFeatureHooks.ReturnWaiting = ExtendedHand_Runtime.ReturnFromRecollection;
            BattleFeatureHooks.AddNew = ExtendedHand_Runtime.AddNew;
            BattleFeatureHooks.Move = ExtendedHand_Runtime.MoveTo;
        }
    }
}
