using System.Runtime.CompilerServices;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;

namespace BEPLibraryShop
{
    internal static class CombatPageCountLabel
    {
        private sealed class Fit
        {
            internal float Original;
            internal float Applied;
        }

        private static readonly ConditionalWeakTable<TMP_Text, Fit> fits = new ConditionalWeakTable<TMP_Text, Fit>();

        private static void Refresh(UIOriginCardSlot slot, TMP_Text label)
        {
            if (!label) return;
            if (fits.TryGetValue(label, out var fit))
            {
                // Slots are reused for small stacks, basic pages, and other mods' captions.
                if (Mathf.Approximately(label.fontSize, fit.Applied)) label.fontSize = fit.Original;
                fits.Remove(label);
            }
            var card = slot.CardModel;
            if (card == null || card.num <= 99 || label.text != "x99") return;
            label.text = "x" + card.num;

            var rect = label.rectTransform;
            var badge = rect.parent as RectTransform;
            if (!badge || label.enableAutoSizing || rect.localScale.x == 0) return;
            // TMP's preferred width excludes the outer padding of the rendered glyph quads.
            float width = Mathf.Min(rect.rect.width, badge.rect.width / Mathf.Abs(rect.localScale.x)) * .88f;
            float needed = label.GetPreferredValues(label.text, float.PositiveInfinity, float.PositiveInfinity).x;
            if (width <= 0 || needed <= width) return;

            // The native badge is narrower than its centred text rect in all three screens.
            fit = new Fit { Original = label.fontSize, Applied = label.fontSize * width / needed };
            fits.Add(label, fit);
            label.fontSize = fit.Applied;
        }

        [HarmonyPatch(typeof(UIInvenCardSlot), nameof(UIInvenCardSlot.RefreshNumbersData))]
        private static class Inventory
        {
            private static void Postfix(UIInvenCardSlot __instance, TextMeshProUGUI ___txt_cardNumbers) =>
                Refresh(__instance, ___txt_cardNumbers);
        }

        [HarmonyPatch(typeof(UIGachaCardSlot), nameof(UIGachaCardSlot.RefreshNumbersData))]
        private static class Gacha
        {
            private static void Postfix(UIGachaCardSlot __instance, TextMeshProUGUI ___txt_Number) =>
                Refresh(__instance, ___txt_Number);
        }

        [HarmonyPatch(typeof(UIRewardAlarmCardSlot), nameof(UIRewardAlarmCardSlot.RefreshNumbersData))]
        private static class Reward
        {
            private static void Postfix(UIRewardAlarmCardSlot __instance, TextMeshProUGUI ___txt_Number) =>
                Refresh(__instance, ___txt_Number);
        }
    }
}
