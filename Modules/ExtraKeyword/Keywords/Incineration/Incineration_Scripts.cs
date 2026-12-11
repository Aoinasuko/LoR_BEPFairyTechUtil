using System;
using System.Collections.Generic;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class Incineration_Scripts
    {
        private static readonly Dictionary<string, string[]> Keywords = new Dictionary<string, string[]>();

        internal static void AddKeywords(string[] scripts, List<string> output)
        {
            if (scripts == null) return;
            foreach (var name in scripts)
            {
                if (!Keywords.TryGetValue(name, out var keys))
                {
                    var ability = Singleton<AssemblyManager>.Instance.CreateInstance_DiceCardSelfAbility(name);
                    if (ability == null) continue;
                    Keywords[name] = keys = ability.Keywords ?? Array.Empty<string>();
                }
                foreach (var key in keys)
                    if (!output.Contains(key)) output.Add(key);
            }
        }

        internal static void Activate(BattleUnitModel owner, BattleDiceCardModel page, LorId source)
        {
            var scripts = Page_Keywords.GetIncinerationScripts(source);
            if (scripts == null) return;
            foreach (var name in scripts)
            {
                try
                {
                    var ability = Singleton<AssemblyManager>.Instance.CreateInstance_DiceCardSelfAbility(name);
                    if (ability == null)
                    {
                        Debug.LogWarning("[BEPKeywordSet] Unknown Incineration script '" + name + "' on " + source);
                        continue;
                    }
                    // Burning a page has an owner and a physical card, but no combat target or dice action.
                    ability.card = new BattlePlayingCardDataInUnitModel { owner = owner, card = page, cardAbility = ability };
                    if (ability is Incineration_Ability burn) burn.OnIncinerate(owner, page);
                    else ability.OnUseCard();
                }
                catch (Exception error)
                {
                    Debug.LogWarning("[BEPKeywordSet] Incineration script '" + name + "' on " + source + ": " + error);
                }
            }
        }
    }
}
