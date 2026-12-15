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
            BattleFeatureHooks.CreateDefense = BEPExtraDice_Retained.CreateDefense;
            BattleFeatureHooks.BeginClashCard = BEPExtraDice_Retained.BeginClashCard;
            BattleFeatureHooks.OrderReserve = BEPExtraDice_Retained.OrderReserve;
        }
        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityKeywords))]
        private static class Patch_PageTooltips
        {
            private static void Postfix(DiceCardXmlInfo card, List<string> __result)
            {
                var id = card.id;
                var displayDice = Coin_ActionPreview.DisplayDice(card, card.DiceBehaviourList);
                if (Coin_BasePowerDescription.TryGet(id, out _) && !__result.Contains("BEPBasePower"))
                    __result.Add("BEPBasePower");
                foreach (var die in displayDice) DieDefinitions.AddKeywords(die, __result);
            }
        }
    }
}
