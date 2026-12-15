using System;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal static class ForbiddenPageStyle
    {
        internal static readonly Color Red = new Color32(238, 65, 65, 255);
        private static readonly Color Glow = new Color32(255, 92, 81, 255);

        // Use the native frame setters and cached palette so hovering, greying out and
        // reusing a slot continue to follow the game's own selection rules.
        private static Action<T, Color> FrameSetter<T>(string method) =>
            (Action<T, Color>)typeof(T).Method(method, new[] { typeof(Color) })
                .CreateDelegate(typeof(Action<T, Color>));

        [HarmonyPatch(typeof(UIOriginCardSlot), nameof(UIOriginCardSlot.SetData))]
        private static class InventoryFrame
        {
            private static readonly Action<UIOriginCardSlot, Color> Frame = FrameSetter<UIOriginCardSlot>("SetFrameColor");
            private static readonly Action<UIOriginCardSlot, Color> Linear = FrameSetter<UIOriginCardSlot>("SetLinearDodgeColor");

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(UIOriginCardSlot __instance, ref Color ___colorFrame,
                ref Color ___colorLineardodge, NumbersData ___costNumbers)
            {
                if (!CompositionStore.IsForbidden(__instance.CardModel?.ClassInfo)) return;
                Frame(__instance, ___colorFrame = Red);
                Linear(__instance, ___colorLineardodge = Glow);
                ___costNumbers.SetContentColor(Red);
            }
        }

        [HarmonyPatch(typeof(UIDetailCardSlot), nameof(UIDetailCardSlot.SetData))]
        private static class DetailFrame
        {
            private sealed class Tint
            {
                internal Image Frame;
                internal Color Previous;
            }

            private static readonly ConditionalWeakTable<UIDetailCardSlot, Tint> Applied =
                new ConditionalWeakTable<UIDetailCardSlot, Tint>();

            [HarmonyPriority(Priority.Last)]
            private static void Prefix(UIDetailCardSlot __instance)
            {
                if (!Applied.TryGetValue(__instance, out var tint)) return;
                if (tint.Frame != null && tint.Frame.color == Red) tint.Frame.color = tint.Previous;
                Applied.Remove(__instance);
            }

            [HarmonyAfter("Mod.Luca1125.CustomRarityUtil"), HarmonyPriority(Priority.Last)]
            private static void Postfix(UIDetailCardSlot __instance)
            {
                if (!CompositionStore.IsForbidden(__instance.CardModel?.ClassInfo)) return;
                var frame = __instance.transform.Find("[Rect]Pivot/[Rect]RightPanel/[Rect]Frame/[Image]BgFrame")
                    ?.GetComponent<Image>();
                if (frame == null) return;
                Applied.Add(__instance, new Tint { Frame = frame, Previous = frame.color });
                frame.color = Red;
            }
        }

        [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard))]
        private static class HandFrame
        {
            private static readonly Action<BattleDiceCardUI, Color> Frame = FrameSetter<BattleDiceCardUI>("SetFrameColor");
            private static readonly Action<BattleDiceCardUI, Color> Linear = FrameSetter<BattleDiceCardUI>("SetLinearDodgeColor");

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleDiceCardUI __instance, BattleDiceCardModel cardModel, ref Color ___colorFrame,
                ref Color ___colorLineardodge, ref Color ___colorLineardodge_deactive)
            {
                if (!CompositionStore.IsForbidden(cardModel?.XmlData)) return;
                Frame(__instance, ___colorFrame = Red);
                ___colorLineardodge_deactive = Red;
                Linear(__instance, ___colorLineardodge = Glow);
            }
        }
    }
}
