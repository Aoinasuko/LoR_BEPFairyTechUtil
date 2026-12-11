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
        private static readonly Regex SourceChoiceLabel = new Regex(
            @"(?m)^[ \t]*\[(?:択一|Choice)[ \t]*[:：][^\]\r\n]*\][ \t]*(?:\r?\n)?");
        private static readonly ConditionalWeakTable<DiceCardSelfAbilityBase, DiceCardSelfAbilityBase[]> Children =
            new ConditionalWeakTable<DiceCardSelfAbilityBase, DiceCardSelfAbilityBase[]>();

        internal static void Install(Harmony harmony, Assembly pageAppend)
        {
            var effects = pageAppend.GetInscriptionType("Effects");
            var combined = pageAppend.GetInscriptionType("CombinedPageAbility");
            var constructor = AccessTools.DeclaredConstructor(combined, new[] { typeof(DiceCardSelfAbilityBase[]) });
            harmony.Patch(constructor, postfix: Hook(nameof(RememberChildren)));
            harmony.Patch(AccessTools.DeclaredMethod(effects, "DescribePages"), postfix: Hook(nameof(DescribeFace)));
            InstallDieParents(harmony, pageAppend, effects);
        }

        private static HarmonyMethod Hook(string name) =>
            new HarmonyMethod(AccessTools.DeclaredMethod(typeof(PageInscription_Effects), name));

        private static void RememberChildren(DiceCardSelfAbilityBase __instance, DiceCardSelfAbilityBase[] __0)
        {
            Children.Add(__instance, __0);
            Page_Keywords.MarkRecollectionChildren(__instance, __0);
        }

        // Both the script-text panel and the battle hand use the host's source descriptions.
        // Keep their effect text, including line breaks, and replace the printed source destinations.
        private static void DescribeFace(DiceCardXmlInfo card, List<string> __result)
        {
            if (!Page_Keywords.IsGenerated(card.id)) return;
            for (int i = __result.Count - 1; i >= 0; i--)
            {
                string body = SourceChoiceLabel.Replace(__result[i] ?? "", "").Trim('\r', '\n');
                if (body.Length == 0) __result.RemoveAt(i);
                else __result[i] = body;
            }
            if (!Page_Keywords.TryGetNextGeneratedFace(card.id, out var next)) return;
            var target = ItemXmlDataList.instance.GetCardItem(next, true);
            if (target == null || target.isError) return;
            string name = Singleton<BattleEffectTextsXmlList>.Instance.GetEffectTextName("ChangePageChoice");
            if (string.IsNullOrEmpty(name)) name = TextDataModel.CurrentLanguage == "jp" ? "択一" : "Choice";
            __result.Insert(0, "[" + name + (name == "択一" ? ":" : ": ") + target.Name + "]");
        }
    }
}
