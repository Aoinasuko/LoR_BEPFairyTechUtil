using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UI;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PackageChecks")]

namespace BEPFTU.BattlePageDescSize
{
    public sealed class Entry : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string id = "bep.fairytechutil.battlepagedescsize";
            if (Harmony.HasAnyPatches(id)) return;
            SizeSettings.Load();
            new Harmony(id).PatchAll(typeof(Entry).Assembly);
        }

        public static void Open() => SizeMenu.Open();
    }

    [HarmonyPatch]
    internal static class LibraryPages
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(UIDetailCardSlot), nameof(UIDetailCardSlot.SetData));
            yield return AccessTools.DeclaredMethod(typeof(UIDetailEgoCardSlot), nameof(UIDetailEgoCardSlot.SetData));
        }

        [HarmonyPriority(Priority.First)]
        private static void Prefix(UIOriginCardSlot __instance) => DescriptionLayout.Restore(__instance);

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(UIOriginCardSlot __instance, DiceCardItemModel cardmodel, GameObject ___ob_selfAbility,
            TMPro.TextMeshProUGUI ___txt_selfAbility, List<UIDetailCardDescSlot> ___rightDescSlotList,
            KeywordListUI ___keywordListUI_R, bool ___OnKeyword)
        {
            if (cardmodel == null || !___ob_selfAbility) return;
            // The inscription workbench and the shop size their own detached previews.
            if (!___OnKeyword && !__instance.GetComponentInParent<UICardEquipInfoPanel>()) return;
            DescriptionLayout.Library(__instance, ___ob_selfAbility, ___txt_selfAbility, ___rightDescSlotList,
                ___keywordListUI_R, SizeSettings.Scale);
        }
    }

    [HarmonyPatch]
    internal static class BattlePages
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard));
            yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetEgoCardForPopup));
        }

        [HarmonyPriority(Priority.First)]
        private static void Prefix(BattleDiceCardUI __instance) => DescriptionLayout.Restore(__instance);

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(BattleDiceCardUI __instance, bool ___isEmotionSelectedPopup)
        {
            if (!__instance.selfAbilityArea || __instance.CardModel == null) return;
            if (__instance.isProfileCard || __instance.IsEntered || ___isEmotionSelectedPopup)
                DescriptionLayout.Battle(__instance, ___isEmotionSelectedPopup, SizeSettings.Scale);
        }
    }

    [HarmonyPatch]
    internal static class HandDetails
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.ShowDetail));
            yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.HideDetail));
            yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetDefault));
        }

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(BattleDiceCardUI __instance, bool ___isEmotionSelectedPopup)
        {
            if (__instance.isProfileCard || ___isEmotionSelectedPopup) return;
            DescriptionLayout.Restore(__instance);
            // Show and Hide can both be ignored while a page is selected.
            if (__instance.IsEntered && __instance.selfAbilityArea && __instance.CardModel != null)
                DescriptionLayout.Battle(__instance, false, SizeSettings.Scale);
        }
    }
}
