using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard))]
    internal static class Choice_DescriptionLayout
    {
        private static void Postfix(BattleDiceCardUI __instance, BattleDiceCardModel cardModel)
        {
            if (Choice_Page.IsChoice(cardModel))
                RebuildRows(__instance.selfAbilityArea);
        }

        internal static void RebuildRows(GameObject abilityRow)
        {
            // Both card renderers resize the ability row around its centre. Reposition
            // it and the dice below it using the parent layout's top edge.
            if (abilityRow == null) return;
            var rows = abilityRow.transform.parent as RectTransform;
            if (rows != null && rows.gameObject.activeInHierarchy)
                LayoutRebuilder.ForceRebuildLayoutImmediate(rows);
        }
    }
}
