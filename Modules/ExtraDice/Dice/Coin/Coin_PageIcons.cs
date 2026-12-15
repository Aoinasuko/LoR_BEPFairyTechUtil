using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal static class Coin_PageIcons
    {
        private sealed class Binding
        {
            internal Sprite PreviousOverride;
            internal Color PreviousColor;
        }

        private static readonly ConditionalWeakTable<Image, Binding> Bindings = new ConditionalWeakTable<Image, Binding>();

        private static void Restore(Image image)
        {
            if (image == null || !Bindings.TryGetValue(image, out var binding)) return;
            image.overrideSprite = binding.PreviousOverride;
            image.color = binding.PreviousColor;
            Bindings.Remove(image);
        }

        private static void Apply(Image image, DiceBehaviour die)
        {
            if (image == null) return;
            var style = DieDefinitions.CoinStyle(die);
            if (style == null) return;
            var binding = Bindings.GetValue(image, i => new Binding
            {
                PreviousOverride = i.overrideSprite != i.sprite ? i.overrideSprite : null,
                PreviousColor = i.color
            });
            image.overrideSprite = Coin_Faces.Side(die.Detail, style, true, false, page: true);
            image.color = new Color(1f, 1f, 1f, binding.PreviousColor.a);
        }

        private static void RestoreAll(IList<Image> icons)
        {
            if (icons != null) foreach (var icon in icons) Restore(icon);
        }

        private static void ApplyAll(IList<Image> icons, List<DiceBehaviour> dice)
        {
            if (icons == null || dice == null) return;
            for (int i = 0; i < Math.Min(icons.Count, dice.Count); i++) Apply(icons[i], dice[i]);
        }

        [HarmonyPatch(typeof(UIOriginCardSlot), nameof(UIOriginCardSlot.SetData))]
        private static class Patch_Library
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(Image[] ___img_BehaviourIcons) => RestoreAll(___img_BehaviourIcons);

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(DiceCardItemModel cardmodel, Image[] ___img_BehaviourIcons) =>
                ApplyAll(___img_BehaviourIcons, cardmodel?.GetBehaviourList());
        }

        [HarmonyPatch]
        private static class Patch_Hand
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard));
                yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetEgoCardForPopup));
            }

            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleDiceCardUI __instance) => RestoreAll(__instance.img_behaviourDetatilList);

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleDiceCardUI __instance) =>
                ApplyAll(__instance.img_behaviourDetatilList, Coin_ActionPreview.DisplayDice(__instance.CardModel));
        }

        [HarmonyPatch]
        private static class Patch_Detail
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIDetailCardDescSlot), nameof(UIDetailCardDescSlot.SetBehaviourInfo));
                yield return AccessTools.Method(typeof(BattleDiceCard_BehaviourDescUI), nameof(BattleDiceCard_BehaviourDescUI.SetBehaviourInfo));
            }

            [HarmonyPriority(Priority.First)]
            private static void Prefix(Image ___img_detail) => Restore(___img_detail);

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(DiceBehaviour behaviour, Image ___img_detail) => Apply(___img_detail, behaviour);
        }
    }
}
