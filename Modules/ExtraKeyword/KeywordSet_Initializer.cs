using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using LOR_DiceSystem;
using BEPFTU.Base;

namespace BEPKeywordSet
{
    public sealed class KeywordSet_Initializer : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string patchId = "bep.fairytechutil.extrakeyword";
            if (Harmony.HasAnyPatches(patchId)) return;
            RegisterHooks();
            Page_Keywords.Reload();
            PageInscription_Integration.Install();
            EffectResources.Register("ExtraKeyword");
            var icons = Path.Combine(ModPaths.ModRoot, "Resource", "BuffIcons");
            if (Directory.Exists(icons))
                foreach (var file in Directory.GetFiles(icons, "*.png"))
                    DeviceOfHermes.Resource.Artwork.SetBattleUnitBufSprite(file);
            var sounds = Path.Combine(ModPaths.ModRoot, "Resource", "Sounds");
            var game = GlobalGameManager.Instance;
            if (game != null && Directory.Exists(sounds))
            {
                game.StartCoroutine(Keyword_EffectSound.Burn.Load(sounds));
                game.StartCoroutine(Keyword_EffectSound.Evolution.Load(sounds));
            }
            new Harmony(patchId).PatchAll(typeof(KeywordSet_Initializer).Assembly);
        }

        internal static void RegisterHooks()
        {
            BattleFeatureHooks.GroupTargetLimit = GroupCombat_Targets.PageLimit;
            BattleFeatureHooks.SetGroupTargets = GroupCombat_Targets.SetTargets;
            BattleFeatureHooks.IsReserved = Incineration_Runtime.IsReserved;
            BattleFeatureHooks.Remaining = (owner, page) =>
                Keyword_Utilities.TryGetRecollectionRemaining(owner, page, out int turns) ? (int?)turns : null;
            BattleFeatureHooks.Wait = Recollection_Runtime.Wait;
            BattleFeatureHooks.WaitTurns = id => Page_Keywords.TryGetRecollectionWait(id, out int turns) ? turns : 1;
            BattleFeatureHooks.ForgetWaiting = (owner, page) => Recollection_Runtime.Get(owner)?.RemoveCard(page);
            BattleFeatureHooks.Advance = owner => Recollection_Runtime.Get(owner)?.AdvanceWaitingPages();
        }
        public const string PackageId = ModPaths.PackageId;

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityKeywords))]
        private static class Patch_PageTooltips
        {
            private static void Postfix(DiceCardXmlInfo card, List<string> __result)
            {
                var id = card.id;
                if (PageInscription_Adapter.GroupCount(card) > 0 && !__result.Contains("BEPGroupCombat"))
                    __result.Add("BEPGroupCombat");
                if (PageInscription_Adapter.IsBanned(card) && !__result.Contains("BEPBanned"))
                    __result.Add("BEPBanned");
                if (PageInscription_Adapter.EvolutionOf(card) != null && !__result.Contains("BEPEvolution"))
                    __result.Add("BEPEvolution");
                if (Page_Keywords.HasIncineration(id) && !__result.Contains("BEPIncineration"))
                    __result.Add("BEPIncineration");
                Incineration_Scripts.AddKeywords(Page_Keywords.GetIncinerationScripts(id), __result);
                if (Page_Keywords.TryGetRecollectionWait(id, out _) && !__result.Contains("BEPReturnCard"))
                    __result.Add("BEPReturnCard");
                if ((Page_Keywords.TryGetChoiceTarget(id, out _) || card.Keywords.Contains("ChangePageChoice"))
                    && !__result.Contains("ChangePageChoice"))
                    __result.Add("ChangePageChoice");
            }
        }
    }
}
