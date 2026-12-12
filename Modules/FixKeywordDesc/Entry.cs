using System.Collections.Generic;
using BEPKeywordSet;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPFTU.FixKeywordDesc
{
    public sealed class Entry : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string patchId = "bep.fairytechutil.fixkeyworddesc";
            if (!Harmony.HasAnyPatches(patchId))
                new Harmony(patchId).PatchAll(typeof(Entry).Assembly);
        }
    }

    [HarmonyPatch(typeof(KeywordListUI), nameof(KeywordListUI.Init))]
    internal static class KeywordDescriptions
    {
        // PageAppend has its own limited-slot fallback when this feature is disabled.
        [HarmonyBefore("bep.fairytechutil.pageappend")]
        private static bool Prefix(KeywordListUI __instance, DiceCardXmlInfo cardInfo, List<DiceBehaviour> behaviourList,
            bool ___isBattleHandUI, float ___CHANGE_Height, ref Dictionary<string, int> ___keywordDict)
        {
            var slots = __instance.keywordList;
            if (slots == null || slots.Length == 0) return false;
            var text = Singleton<BattleEffectTextsXmlList>.Instance;
            var seen = new Dictionary<string, int>();
            var entries = new List<(string Title, string Description)>();

            void Add(IEnumerable<string> keys, bool requireDescription = false)
            {
                if (keys == null) return;
                foreach (string key in keys)
                {
                    if (string.IsNullOrEmpty(key) || seen.ContainsKey(key)) continue;
                    var title = text.GetEffectTextName(key);
                    if (string.IsNullOrEmpty(title)) continue;
                    var description = text.GetEffectTextDesc(key);
                    if (requireDescription && string.IsNullOrEmpty(description)) continue;
                    seen.Add(key, 1);
                    entries.Add((title, description));
                }
            }

            if (cardInfo != null)
            {
                var dice = behaviourList ?? cardInfo.DiceBehaviourList;
                // Inscribed pages can have multiple source scripts on the same live die.
                var inscribed = BattleFeatureHooks.InscribedKeywords?.Invoke(cardInfo, dice);
                if (inscribed != null) Add(inscribed);
                else
                {
                    var abilities = Singleton<BattleCardAbilityDescXmlList>.Instance;
                    Add(cardInfo.Keywords);
                    Add(abilities.GetAbilityKeywords(cardInfo));
                    foreach (var die in dice)
                    {
                        if (string.IsNullOrEmpty(die?.Script)) continue;
                        Add(abilities.GetAbilityKeywords_byScript(die.Script), requireDescription: true);
                    }
                }
            }

            ___keywordDict = seen;
            if (___isBattleHandUI)
            {
                var position = __instance.transform.localPosition;
                position.y = entries.Count >= KeywordColumns.Rows ? ___CHANGE_Height : 0f;
                __instance.transform.localPosition = position;
            }

            KeywordColumns.Prepare(__instance, entries.Count);
            slots = __instance.keywordList;
            for (int i = 0; i < slots.Length; i++)
            {
                if (i < entries.Count) slots[i].Init(entries[i].Title, entries[i].Description);
                else slots[i].gameObject.SetActive(false);
            }
            return false;
        }
    }
}
