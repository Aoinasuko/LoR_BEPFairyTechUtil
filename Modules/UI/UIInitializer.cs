using System.Collections.Generic;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    public sealed class UIInitializer : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string patchId = "bep.fairytechutil.ui";
            if (Harmony.HasAnyPatches(patchId)) return;

            new Harmony(patchId).PatchAll(typeof(UIInitializer).Assembly);
        }
        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityKeywords))]
        private static class Patch_PageTooltips
        {
            private static void Prefix(DiceCardXmlInfo card, Dictionary<string, List<string>> ____dictionaryKeywordCache)
            {
                string script = card.Script;
                if (string.IsNullOrEmpty(script) || ____dictionaryKeywordCache.ContainsKey(script)) return;
                // Stock page scripts already resolve in Ruina's own assembly. A mod's page
                // script can supply its own Keywords even on an otherwise ordinary page.
                if (typeof(DiceCardSelfAbilityBase).Assembly.GetType("DiceCardSelfAbility_" + script.Trim()) != null) return;
                var factory = Singleton<AssemblyManager>.Instance;
                if (factory.CreateInstance_DiceCardAbility(script) != null) return;
                var ability = factory.CreateInstance_DiceCardSelfAbility(script);
                if (ability != null)
                    ____dictionaryKeywordCache[script] = new List<string>(ability.Keywords ?? System.Array.Empty<string>());
            }

        }
    }
}
