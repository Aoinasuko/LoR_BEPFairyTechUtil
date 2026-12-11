using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal static class ExtendedAttributionStyle
    {
        internal static readonly Color FrameColor = new Color32(229, 75, 73, 255);
    }

    // All library Key Page previews use this list, including a librarian's equipped page.
    [HarmonyPatch(typeof(UISetInfoSlotListSc), nameof(UISetInfoSlotListSc.SetStatsDataInEquipBook))]
    internal static class ExtendedAttributionDetails
    {
        private static readonly AccessTools.FieldRef<UILibrarianEquipInfoSlot, Image> Frame =
            AccessTools.FieldRefAccess<UILibrarianEquipInfoSlot, Image>("Frame");
        private static readonly AccessTools.FieldRef<UISetInfoSlotListSc, List<UILibrarianEquipInfoSlot>> Slots =
            AccessTools.FieldRefAccess<UISetInfoSlotListSc, List<UILibrarianEquipInfoSlot>>("_slotList");
        private static readonly Action<UISetInfoSlotListSc> Resize = AccessTools.MethodDelegate<Action<UISetInfoSlotListSc>>(
            AccessTools.Method(typeof(UISetInfoSlotListSc), "SetScrollSize"));
        private static readonly Action<UISetInfoSlotListSc> Navigate = AccessTools.MethodDelegate<Action<UISetInfoSlotListSc>>(
            AccessTools.Method(typeof(UISetInfoSlotListSc), "SetSlotsNavigation"));
        private static readonly ConditionalWeakTable<UISetInfoSlotListSc, ExtraRows> Pools =
            new ConditionalWeakTable<UISetInfoSlotListSc, ExtraRows>();

        // Keep the native list sized for the current book. Vanilla activates even its
        // unused rows when switching books or showing the library's empty preview.
        private sealed class ExtraRows : NativeSlotPool<UILibrarianEquipInfoSlot>
        {
            internal UIEquipPagePreviewPanel ClonePreview(UIEquipPagePreviewPanel source, UISetInfoSlotListSc list,
                Transform parent)
            {
                // Instantiate also clones inactive children. Temporarily leave just the
                // authored rows and their serialized references on the inventory template.
                if (rows.Count == 0) return UnityEngine.Object.Instantiate(source, parent, false);
                var slots = Slots(list);
                var extra = new HashSet<UILibrarianEquipInfoSlot>(rows);
                var originals = slots.FindAll(row => !extra.Contains(row));
                var positions = rows.Select(row => new { Row = row.transform, Parent = row.transform.parent,
                    Index = row.transform.GetSiblingIndex() }).OrderBy(place => place.Index).ToArray();
                var parking = new GameObject("Preview rows", typeof(RectTransform));
                parking.SetActive(false);
                try
                {
                    Slots(list) = originals;
                    foreach (var row in rows) row.transform.SetParent(parking.transform, false);
                    return UnityEngine.Object.Instantiate(source, parent, false);
                }
                finally
                {
                    Slots(list) = slots;
                    foreach (var place in positions)
                    {
                        place.Row.SetParent(place.Parent, false);
                        place.Row.SetSiblingIndex(place.Index);
                    }
                    UnityEngine.Object.Destroy(parking);
                }
            }

        }

        internal static UIEquipPagePreviewPanel CloneIngredientPreview(UIEquipPagePreviewPanel source, Transform parent)
        {
            var list = source.GetComponentInChildren<UISetInfoSlotListSc>(true);
            return list != null && Pools.TryGetValue(list, out var pool)
                ? pool.ClonePreview(source, list, parent) : UnityEngine.Object.Instantiate(source, parent, false);
        }

        [HarmonyPriority(Priority.Last)]
        private static void Prefix(UISetInfoSlotListSc __instance, BookModel Bdata,
            List<UILibrarianEquipInfoSlot> ____slotList, out List<PassiveXmlInfo> __state)
        {
            __state = ExtendedAttribution.GetDisplayedPassives(Bdata);
            if (____slotList.Count == 0 || Bdata?.ClassInfo == null) return;
            var models = Bdata.GetPassiveModelList();
            int required = models.Count == 0 ? Bdata.equipeffect.PassiveList.Count : models.Count(model =>
            {
                var passive = model?.originData?.currentpassive;
                return passive != null && passive.id != 9999999 && !passive.isHide;
            });
            required += Bdata.equipeffect.CardList.Count + __state.Count(p => !p.isHide);
            if (Bdata.ClassInfo.RangeType == EquipRangeType.Range || Bdata.ClassInfo.RangeType == EquipRangeType.Hybrid)
                required++;
            if (Pools.TryGetValue(__instance, out var pool) || required > ____slotList.Count)
                (pool ?? Pools.GetOrCreateValue(__instance)).Resize(____slotList, required);
        }

        [HarmonyPatch]
        private static class ClearPreview
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UISetInfoSlotListSc), nameof(UISetInfoSlotListSc.SetDefaultInLibrary));
                yield return AccessTools.Method(typeof(UISetInfoSlotListSc), nameof(UISetInfoSlotListSc.SetUnknown));
            }

            [HarmonyPriority(Priority.Last)]
            private static void Prefix(UISetInfoSlotListSc __instance, List<UILibrarianEquipInfoSlot> ____slotList,
                ref int ___activatedSlotCount)
            {
                if (!Pools.TryGetValue(__instance, out var pool)) return;
                pool.Resize(____slotList, 0);
                ___activatedSlotCount = Math.Min(___activatedSlotCount, ____slotList.Count);
            }
        }

        // Soul cards follow the passive rows. The native caller supplies only a
        // title and description, but the native row also reads a cost and rarity.
        [HarmonyPatch(typeof(UILibrarianEquipInfoSlot), nameof(UILibrarianEquipInfoSlot.SetData))]
        private static class SoulCardRow
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(ref BookPassiveInfo passive, ref bool noCost)
            {
                if (passive != null) return;
                passive = new BookPassiveInfo { passive = new PassiveXmlInfo { rare = Rarity.Common } };
                noCost = true;
            }
        }

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(UISetInfoSlotListSc __instance, BookModel Bdata, List<PassiveXmlInfo> __state,
            List<UILibrarianEquipInfoSlot> ____slotList, ref int ___activatedSlotCount, RectTransform ___rect_scrollContent)
        {
            if (____slotList.Count == 0) return;
            int used = ___activatedSlotCount;
            foreach (var passive in __state ?? ExtendedAttribution.GetDisplayedPassives(Bdata))
            {
                if (passive.isHide) continue;
                if (used == ____slotList.Count)
                {
                    Pools.GetOrCreateValue(__instance).Resize(____slotList, used + 1);
                }
                var row = ____slotList[used++];
                var info = new BookPassiveInfo { passive = passive };
                var icon = passive.isNegative ? UIBookStatsIconType.PassiveNegative : UIBookStatsIconType.Passive;
                row.gameObject.SetActive(true);
                row.SetData(UISpriteDataManager.instance.GetBookStatsIcon(icon), info.name,
                    L10n.Get("AttrEmotionHint") + "\n" + info.desc, info);
                Frame(row).color = ExtendedAttributionStyle.FrameColor;
            }
            if (used == ___activatedSlotCount) return;
            ___activatedSlotCount = used;
            Resize(__instance);
            Navigate(__instance);
            LayoutRebuilder.ForceRebuildLayoutImmediate(___rect_scrollContent);
        }
    }
}
