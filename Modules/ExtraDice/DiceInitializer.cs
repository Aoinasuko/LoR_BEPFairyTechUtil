using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using LOR_DiceSystem;
using BEPFTU.Base;
using DeviceOfHermes.Resource;
using LOR_XML;

namespace BEPKeywordSet
{
    public sealed class DiceInitializer : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string patchId = "bep.fairytechutil.extradice";
            if (Harmony.HasAnyPatches(patchId)) return;
            RegisterHooks();
            DieDefinitions.Reload();
            EffectResources.Register("ExtraDice");
            TextModel.OnLoadLocalize += LoadAbilityText;
            LoadAbilityText(TextDataModel.CurrentLanguage);
            if (GlobalGameManager.Instance != null)
                GlobalGameManager.Instance.StartCoroutine(Keyword_EffectSound.Resonance.Load(Path.Combine(ModPaths.ModRoot, "Resource", "Sounds")));
            new Harmony(patchId).PatchAll(typeof(DiceInitializer).Assembly);
        }

        private static void LoadAbilityText(string language)
        {
            TextModel.SetBattleCardAbilityDesc(new BattleCardAbilityDesc
            {
                id = "BEPVoidClaw",
                desc = new List<string> { language == "jp"
                    ? "[的中] 相手のページのダイスを全て、この接待の間虚無ダイスに変える"
                    : "[On Hit] Turn all dice on the opposing page into Void dice for the rest of this reception." }
            }, replace: true);
        }

        internal static void RegisterHooks()
        {
            BattleFeatureHooks.Dice = new DiceApi();
            BattleFeatureHooks.CreateDefense = Retained_DieRuntime.CreateDefense;
            BattleFeatureHooks.BeginClashCard = Retained_DieRuntime.BeginClashCard;
            BattleFeatureHooks.OrderReserve = Retained_DieRuntime.OrderReserve;
        }
        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityKeywords))]
        private static class Patch_PageTooltips
        {
            private static void Postfix(DiceCardXmlInfo card, List<string> __result)
            {
                var id = card.id;
                var displayDice = Coin_ActionPreview.DisplayDice(card, card.DiceBehaviourList);
                if (displayDice.Exists(Void_Die.IsVoid) && !__result.Contains("BEPVoidDie"))
                    __result.Add("BEPVoidDie");
                if (Coin_BasePowerDescription.TryGet(id, out _) && !__result.Contains("BEPBasePower"))
                    __result.Add("BEPBasePower");
                if (card.DiceBehaviourList.Exists(Linked_Die.IsLinked) && !__result.Contains("BEPLinkedDie"))
                    __result.Add("BEPLinkedDie");
                if (card.DiceBehaviourList.Exists(Guaranteed_Die.IsGuaranteed) && !__result.Contains("BEPGuaranteedDie"))
                    __result.Add("BEPGuaranteedDie");
                if (card.DiceBehaviourList.Exists(Retained_Die.IsRetained) && !__result.Contains("BEPRetainedDie"))
                    __result.Add("BEPRetainedDie");
                if (card.DiceBehaviourList.Exists(Subtractive_Die.IsSubtractive) && !__result.Contains("BEPSubtractiveDie"))
                    __result.Add("BEPSubtractiveDie");
                if (displayDice.Exists(Coin_Die.IsCoin) && !__result.Contains("BEPCoinDie"))
                    __result.Add("BEPCoinDie");
                if (displayDice.Exists(Coin_Die.IsResonance) && !__result.Contains("BEPResonanceCoin"))
                    __result.Add("BEPResonanceCoin");
            }
        }
    }
}
