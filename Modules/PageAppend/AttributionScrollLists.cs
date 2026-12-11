using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal static class AttributionScrollLists
    {
        // Native attribution looks up the recipient and donor in the bound rows,
        // including rows outside the viewport. Keep each real model bound once.
        private static readonly ConditionalWeakTable<UIPassiveSuccessionList, NativeSlotPool<UIPassiveSuccessionSlot>> Left =
            new ConditionalWeakTable<UIPassiveSuccessionList, NativeSlotPool<UIPassiveSuccessionSlot>>();
        private static readonly ConditionalWeakTable<UIPassiveSuccessionCenterEquipBookSlot, NativeSlotPool<UIPassiveSuccessionCenterPassiveSlot>> Center =
            new ConditionalWeakTable<UIPassiveSuccessionCenterEquipBookSlot, NativeSlotPool<UIPassiveSuccessionCenterPassiveSlot>>();

        [HarmonyPatch(typeof(UIPassiveSuccessionList), nameof(UIPassiveSuccessionList.SetEquipModelData))]
        private static class Recipient
        {
            private static readonly Action<UIPassiveSuccessionList> Navigate =
                AccessTools.MethodDelegate<Action<UIPassiveSuccessionList>>(
                    AccessTools.Method(typeof(UIPassiveSuccessionList), "SetSlotsNavigation"));
            private static readonly AccessTools.FieldRef<UIPassiveSuccessionPopup, UIPassiveSuccessionSlot> AnimationSlot =
                AccessTools.FieldRefAccess<UIPassiveSuccessionPopup, UIPassiveSuccessionSlot>("equipAnimSlot");

            [HarmonyPriority(Priority.Last)]
            private static void Prefix(UIPassiveSuccessionList __instance, List<PassiveModel> passives,
                RectTransform ___rect_slotsLayout, out float __state)
            {
                var slots = __instance.slotlist;
                var pool = Left.GetOrCreateValue(__instance);
                __state = pool.Expanded ? ___rect_slotsLayout.rect.height : 0f;
                // The game parents its one transfer animation to the last edited row.
                // Do not copy that animated child into every new recipient slot.
                int template = 0;
                if (passives.Count > slots.Count && slots.Count > 1 && __instance.panel != null &&
                    AnimationSlot(__instance.panel)?.transform.parent == slots[0].transform) template = 1;
                if (pool.Resize(slots, passives.Count, template)) Navigate(__instance);
                var selected = __instance.currentSelctedSlot;
                if (selected != null)
                {
                    int index = slots.IndexOf(selected);
                    if (index < 0 || index >= passives.Count || selected.passivemodel != passives[index])
                        __instance.currentSelctedSlot = null;
                }
                // SetEmptyDefault clears the visuals but FindSlotByCenterPassive still
                // examines the old model when the same panel is reused for a shorter list.
                for (int i = passives.Count; i < slots.Count; i++) slots[i].passivemodel = null;
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(UIPassiveSuccessionList __instance, RectTransform ___rect_slotsLayout,
                ScrollRect ___scroll, float __state)
            {
                if (!Left.TryGetValue(__instance, out var pool)) return;
                // Vanilla sums only row heights. On a long list, the inter-row
                // spacing alone can leave several passives beyond the scroll limit.
                if (pool.Expanded && ___rect_slotsLayout.GetComponent<VerticalLayoutGroup>() is VerticalLayoutGroup layout)
                {
                    int visible = 0;
                    foreach (var slot in __instance.slotlist)
                        if (slot.gameObject.activeSelf) visible++;
                    float gaps = layout.padding.vertical + Mathf.Max(0, visible - 1) * layout.spacing;
                    ___rect_slotsLayout.sizeDelta += Vector2.up * gaps;
                }
                if (__state <= ___rect_slotsLayout.rect.height) return;
                // After a smaller book replaces a long one, show its rows immediately;
                // an elastic ScrollRect otherwise eases back from far beyond the end.
                var viewport = ___scroll.viewport ?? (RectTransform)___scroll.transform;
                float maxY = Mathf.Max(0f, ___rect_slotsLayout.rect.height - viewport.rect.height);
                var position = ___rect_slotsLayout.anchoredPosition;
                float y = Mathf.Clamp(position.y, 0f, maxY);
                if (y == position.y) return;
                ___scroll.StopMovement();
                ___rect_slotsLayout.anchoredPosition = new Vector2(position.x, y);
            }
        }

        [HarmonyPatch]
        private static class RevealRecipient
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIPassiveSuccessionList), nameof(UIPassiveSuccessionList.SetAnimationReveal));
                yield return AccessTools.Method(typeof(UIPassiveSuccessionList), nameof(UIPassiveSuccessionList.SetEquipAnimationReveal));
            }

            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(UIPassiveSuccessionList __instance)
            {
                if (!Left.TryGetValue(__instance, out var pool) || !pool.Expanded) return true;
                // The native reveal waits a frame for each row, including offscreen ones.
                __instance.SetAnimationDefault();
                return false;
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionCenterEquipBookSlot), nameof(UIPassiveSuccessionCenterEquipBookSlot.SetPassiveList))]
        private static class Donor
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(UIPassiveSuccessionCenterEquipBookSlot __instance, ref List<PassiveModel> passivemodels,
                bool origin, List<UIPassiveSuccessionCenterPassiveSlot> ___passiveSlotList)
            {
                if (__instance.isAnimSlot || ___passiveSlotList.Count == 0) return;
                var slots = ___passiveSlotList;
                if (!Center.TryGetValue(__instance, out var pool))
                {
                    if (passivemodels.Count <= slots.Count) return;
                    pool = Center.GetOrCreateValue(__instance);
                }
                passivemodels = passivemodels.FindAll(model =>
                    (origin ? model.originpassive : model.originData.currentpassive).id != 9999999 &&
                    model.reservedData.currentpassive.id != 9999999);
                var last = slots[slots.Count - 1].selectable;
                if (!pool.Resize(slots, passivemodels.Count)) return;
                if (__instance.LastSlotSelectable == last)
                    __instance.LastSlotSelectable = slots[slots.Count - 1].selectable;
                __instance.SetSlotsNavigation();
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionCenterEquipBookSlot), nameof(UIPassiveSuccessionCenterEquipBookSlot.GetPassiveSlot))]
        private static class FindDonor
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(UIPassiveSuccessionCenterEquipBookSlot __instance, PassiveModel passive,
                List<UIPassiveSuccessionCenterPassiveSlot> ___passiveSlotList,
                ref UIPassiveSuccessionCenterPassiveSlot __result)
            {
                if (!Center.TryGetValue(__instance, out _)) return true;
                var id = passive?.reservedData?.currentpassive?.id;
                __result = id == null || id == 9999999 ? null :
                    ___passiveSlotList.Find(slot => slot.Passivemodel?.originpassive?.id == id);
                return false;
            }
        }
    }
}
