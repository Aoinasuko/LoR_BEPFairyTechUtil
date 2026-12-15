using System.Collections.Generic;
using System.IO;
using DeviceOfHermes;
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
            StageEvents.BeforeStartBattle -= GroupCombat_Battle.PromoteSurvivingTargets;
            StageEvents.BeforeStartBattle += GroupCombat_Battle.PromoteSurvivingTargets;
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
                => Page_Keywords.AddTooltips(card, __result);
        }
    }
}
