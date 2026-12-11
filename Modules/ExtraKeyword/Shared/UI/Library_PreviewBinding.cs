using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UI;
using UnityEngine;

namespace BEPKeywordSet
{
    [HarmonyPatch]
    internal static class Library_PreviewBinding
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(UIDetailCardSlot), nameof(UIDetailCardSlot.SetData));
            yield return AccessTools.DeclaredMethod(typeof(UIDetailEgoCardSlot), nameof(UIDetailEgoCardSlot.SetData));
        }

        private static void Postfix(UIOriginCardSlot __instance, DiceCardItemModel cardmodel, GameObject ___ob_selfAbility)
        {
            var page = cardmodel?.ClassInfo;
            bool hasEvolution = page != null && PageInscription_Adapter.EvolutionOf(page) != null;
            bool hasChoice = page != null && Page_Keywords.TryGetChoiceTarget(page.id, out _);
            var preview = __instance.GetComponent<Library_PagePreview>();
            if (preview == null)
            {
                if (!hasEvolution && !hasChoice) return;
                preview = __instance.gameObject.AddComponent<Library_PagePreview>();
            }
            preview.Bind(__instance, cardmodel, hasEvolution, hasChoice);
            if (preview.enabled && cardmodel != null)
                Choice_DescriptionLayout.RebuildRows(___ob_selfAbility);
        }
    }
}
