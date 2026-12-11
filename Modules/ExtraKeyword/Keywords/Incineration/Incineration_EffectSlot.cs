using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BEPKeywordSet
{
    // The physical page stays in the hand while the detached image burns. Hide only its
    // drawing, with no change to the stock slot's model, selection, input or layout.
    internal sealed class Incineration_EffectSlot
    {
        private static readonly Dictionary<BattleDiceCardUI, Incineration_EffectSlot> Hidden =
            new Dictionary<BattleDiceCardUI, Incineration_EffectSlot>();
        private readonly BattleDiceCardUI view;
        private readonly BattleDiceCardModel card;
        private CanvasGroup group;
        private List<Incineration_GraphicCover> covers;

        private Incineration_EffectSlot(BattleDiceCardUI view)
        {
            this.view = view;
            card = view.CardModel;
        }

        internal static bool IsHidden(BattleDiceCardUI view) => Hidden.ContainsKey(view);

        internal static Incineration_EffectSlot Hide(BattleDiceCardUI view)
        {
            var slot = new Incineration_EffectSlot(view);
            Hidden.Add(view, slot);
            try
            {
                // Unity only permits one CanvasGroup per object. Existing groups can be
                // under native animation, so keep their alpha and raycast settings intact.
                if (view.GetComponentsInChildren<CanvasGroup>(true).Length == 0)
                    slot.group = view.gameObject.AddComponent<CanvasGroup>();
                if (slot.group != null) slot.group.alpha = 0f;
                else
                {
                    slot.covers = new List<Incineration_GraphicCover>();
                    foreach (var graphic in view.GetComponentsInChildren<Graphic>(true))
                    {
                        var cover = graphic.GetComponent<Incineration_GraphicCover>() ??
                            graphic.gameObject.AddComponent<Incineration_GraphicCover>();
                        slot.covers.Add(cover);
                        cover.SetHidden(graphic, true);
                    }
                }
                return slot;
            }
            catch { slot.Release(); throw; }
        }

        internal void CheckBinding()
        {
            if (view == null || !view.isActiveAndEnabled || !ReferenceEquals(card, view.CardModel)) Release();
        }

        internal void Release()
        {
            if (!Hidden.TryGetValue(view, out var slot) || !ReferenceEquals(this, slot)) return;
            Hidden.Remove(view);
            if (group != null)
            {
                // Destroy is deferred. Remove our visual effect synchronously before any
                // completion callback can reuse or repaint this slot.
                group.alpha = 1f;
                group.enabled = false;
                Object.Destroy(group);
            }
            if (covers != null)
                foreach (var cover in covers)
                    if (cover != null) cover.Reveal();
        }

        [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard))]
        private static class Patch_BindCard
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleDiceCardUI __instance, BattleDiceCardModel cardModel)
            {
                if (Hidden.TryGetValue(__instance, out var slot) && !ReferenceEquals(slot.card, cardModel))
                    slot.Release();
            }
        }

        [HarmonyPatch]
        private static class Patch_LeaveCard
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetEgoCardForPopup));
                yield return AccessTools.DeclaredMethod(typeof(BattleDiceCardUI), "OnDisable");
            }

            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleDiceCardUI __instance)
            {
                if (Hidden.TryGetValue(__instance, out var slot)) slot.Release();
            }
        }
    }
}
