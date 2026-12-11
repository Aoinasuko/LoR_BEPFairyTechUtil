using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    internal static partial class Effects
    {
        // The same physical floor E.G.O page can be inspected or used by another librarian.
        // Keep its undecorated XML so a new battle card created from that XML cannot inherit the owner's legacy.
        private static readonly ConditionalWeakTable<DiceCardXmlInfo, DiceCardXmlInfo> BeforeLore =
            new ConditionalWeakTable<DiceCardXmlInfo, DiceCardXmlInfo>();

        internal static bool HasLore(DiceCardXmlInfo page) => page != null && BeforeLore.TryGetValue(page, out _);
        internal static DiceCardXmlInfo WithoutLore(DiceCardXmlInfo page) =>
            page != null && BeforeLore.TryGetValue(page, out var original) ? original : page;

        // A physical inscription can exhaust because its material temporarily leaves
        // the deck (e.g. Reminiscence). Its generated option is not a printed Legacy.
        // Compose already flattens nested recipes and retains each original definition.
        internal static bool HasPrintedSingleUse(DiceCardXmlInfo page)
        {
            if (page == null) return false;
            if (Pages.TryGetValue(page, out var sources))
                return sources.Any(source => source.optionList?.Contains(CardOption.ExhaustOnUse) == true);
            return page.optionList?.Contains(CardOption.ExhaustOnUse) == true;
        }

        internal static string PageEffectText(DiceCardXmlInfo page, bool includeExhaust = false)
        {
            // Asking for a native description by ID re-enters the hand UI hook. Temporarily
            // clear that particular preview so a vanilla page can describe its own base effect.
            var displayed = handDescription;
            handDescription = null;
            try
            {
                var descriptions = Singleton<BattleCardAbilityDescXmlList>.Instance;
                var sources = Sources(page);
                // A generated page may have extra UI headings for its own alternate
                // faces. The passive describes just its printed source abilities.
                var lines = includeExhaust ? DescribeSources(descriptions, page, sources, 0)
                    : DescribePages(descriptions, page, sources);
                if (includeExhaust && CoreFusionLore.HasSingleUse(page))
                    lines.InsertRange(0, descriptions.GetAbilityDesc("exhaustOnUseText"));
                return string.Join("\n", lines);
            }
            finally { handDescription = displayed; }
        }

        internal static DiceCardXmlInfo WithLore(DiceCardXmlInfo page, DiceCardXmlInfo lore)
        {
            page = WithoutLore(page);
            var copy = page.Copy(true);
            copy.Spec = page.Spec.Copy();
            copy.Keywords = new List<string>(page.Keywords);
            copy.EgoMaxCooltimeValue = page.EgoMaxCooltimeValue;
            copy.MaxNum = page.MaxNum;
            if (CoreFusionLore.HasSingleUse(lore) && copy.optionList?.Contains(CardOption.ExhaustOnUse) != true)
            {
                copy.optionList = new List<CardOption>(page.optionList ?? new List<CardOption>()) { CardOption.ExhaustOnUse };
            }
            var sources = Sources(page).Concat(Sources(lore)).ToArray();
            Pages.Remove(copy);
            Pages.Add(copy, sources);
            BeforeLore.Add(copy, page);
            if (ConsumedAbilities.TryGetValue(page, out var oldSlots))
            {
                var slots = new bool[sources.Length];
                Array.Copy(oldSlots, slots, oldSlots.Length);
                ConsumedAbilities.Remove(copy);
                ConsumedAbilities.Add(copy, slots);
            }
            int first = FirstLiveScript(copy, sources);
            if (string.IsNullOrEmpty(copy.Script) && first >= 0) copy.Script = sources[first].Script;
            // Some rarity providers make a shallow copy even when a deep copy was requested.
            if (ReferenceEquals(copy.DiceBehaviourList, page.DiceBehaviourList))
                copy.DiceBehaviourList = page.DiceBehaviourList.Select(d => d.Copy()).ToList();
            for (int i = 0; i < copy.DiceBehaviourList.Count; i++)
            {
                var die = copy.DiceBehaviourList[i];
                if (!Dice.TryGetValue(die, out _)) Dice.Add(die, Sources(page, i));
            }
            return copy;
        }
    }
}
