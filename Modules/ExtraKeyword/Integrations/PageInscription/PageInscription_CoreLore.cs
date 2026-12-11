using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static partial class PageInscription_Effects
    {
        private static Action<BattleDiceCardModel, BattleUnitModel> bindLore;
        private static Func<DiceCardXmlInfo, DiceCardXmlInfo> withoutLore;
        private static readonly ConditionalWeakTable<DiceCardSelfAbilityBase, object> LoreOnlyRecollection =
            new ConditionalWeakTable<DiceCardSelfAbilityBase, object>();
        private static readonly object Inherited = new object();
        private static readonly Regex BurnHeading = new Regex(@"^(?:焼却|Incineration)(?:[ \t　]+[0-9０-９]+)?$");

        internal static void InstallLore(Harmony harmony, Assembly host)
        {
            var battle = host.GetInscriptionType("CoreLoreBattle");
            var effects = host.GetInscriptionType("Effects");
            bindLore = (Action<BattleDiceCardModel, BattleUnitModel>)AccessTools.DeclaredMethod(battle, "Bind")
                .CreateDelegate(typeof(Action<BattleDiceCardModel, BattleUnitModel>));
            withoutLore = (Func<DiceCardXmlInfo, DiceCardXmlInfo>)AccessTools.DeclaredMethod(effects, "WithoutLore")
                .CreateDelegate(typeof(Func<DiceCardXmlInfo, DiceCardXmlInfo>));
            var inspectChildren = Hook(nameof(MarkLoreRecollection));
            inspectChildren.after = new[] { "bep.fairytechutil.pageappend" };
            harmony.Patch(AccessTools.DeclaredMethod(typeof(BattleDiceCardModel),
                nameof(BattleDiceCardModel.CreateDiceCardSelfAbilityScript)), postfix: inspectChildren);
            var describe = AccessTools.DeclaredMethod(effects, "LoreSourceText");
            if (describe != null) harmony.Patch(describe, postfix: Hook(nameof(DescribeLoreSource)));
        }

        // Choice caches one undecorated XML and hand script per physical face. The host
        // restores those original objects before flipping, then decorates the new face.
        internal static BattleUnitModel LoreOwner(BattleDiceCardModel card) =>
            withoutLore != null && withoutLore(card.XmlData) != card.XmlData ? card.owner : null;

        internal static void BindLore(BattleDiceCardModel card, BattleUnitModel owner) => bindLore(card, owner);

        internal static bool SameLoreSource(DiceCardXmlInfo current, DiceCardXmlInfo saved) =>
            withoutLore(current) != current && pages.TryGetValue(current, out var live) && pages.TryGetValue(saved, out var previous) &&
            live.Length == previous.Length && ReferenceEquals(live[live.Length - 1], previous[previous.Length - 1]);

        internal static bool IsLoreOnlyRecollection(DiceCardSelfAbilityBase ability) =>
            ability != null && LoreOnlyRecollection.TryGetValue(ability, out _);

        private static void MarkLoreRecollection(BattleDiceCardModel __instance, DiceCardSelfAbilityBase __result)
        {
            if (__result == null) return;
            var live = __instance.XmlData;
            var original = withoutLore(live);
            if (original == live) return;
            int baseSlots = pages.TryGetValue(original, out var sources) ? sources.Length : 1;
            if (Children.TryGetValue(__result, out var children))
            {
                bool baseHandles = false, donorHandles = false;
                for (int i = 0; i < children.Length; i++)
                {
                    if (!Page_Keywords.HandlesRecollection(children[i])) continue;
                    if (i < baseSlots) baseHandles = true;
                    else
                    {
                        donorHandles = true;
                        LoreOnlyRecollection.GetValue(children[i], key => Inherited);
                    }
                }
                if (donorHandles && !baseHandles) LoreOnlyRecollection.GetValue(__result, key => Inherited);
            }
            else if (Page_Keywords.HandlesRecollection(__result) && singleSource(__result) is object part &&
                (int)sourceSlot.GetValue(part) >= baseSlots)
                LoreOnlyRecollection.GetValue(__result, key => Inherited);
        }

        private static void DescribeLoreSource(DiceCardXmlInfo source, ref string __result)
        {
            if (string.IsNullOrEmpty(__result) || !PageInscription_Adapter.HasKeyword(source.id)) return;
            var lines = new List<string>();
            foreach (var row in __result.Split('\n'))
            {
                string text = row.Trim();
                int start = 0;
                bool burn = false;
                while (start < text.Length && text[start] == '[')
                {
                    int end = Page_NumberedAbilityLabel.EndOfTag(text, start, text.Length);
                    if (end < 0) break;
                    var tag = text.Substring(start + 1, end - start - 1);
                    if (BurnHeading.IsMatch(tag)) burn = true;
                    else if (!Page_NumberedAbilityLabel.Metadata.IsMatch(tag)) break;
                    start = end + 1;
                    while (start < text.Length && char.IsWhiteSpace(text[start])) start++;
                }
                // An inline Incineration trigger describes its manual discard callback.
                // A standalone metadata header has no effect on the next source line.
                if (!burn && start < text.Length) lines.Add(text.Substring(start));
            }
            if (lines.Count == 0 && !string.IsNullOrEmpty(source.Script))
                lines.AddRange(Singleton<BattleCardAbilityDescXmlList>.Instance.GetAbilityDesc(source.Script));
            __result = string.Join("\n", lines);
        }
    }
}
