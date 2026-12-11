using System;
using System.Collections.Generic;
using System.Linq;
using BattleCharacterProfile;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BEPRaidBattle
{
    internal static class BattleHud
    {
        private static readonly List<Action> restore = new List<Action>();

        internal static void Reset()
        {
            for (int i = restore.Count - 1; i >= 0; i--) restore[i]();
            restore.Clear();
            BattleRewardDetails.EndRaid();
            BattlePortraits.EndRaid();
        }

        [HarmonyPatch(typeof(BattleEmotionRewardInfoUI), "SetData")]
        private static class TeamBadgeTooltip
        {
            private static void Prefix(List<UnitBattleDataModel> units, Faction faction,
                List<BattleEmotionRewardSlotUI> ___slots)
            {
                if (faction != Faction.Player || !RaidBattle.Active || ___slots.Count == 0) return;
                // The native panel has a VerticalLayoutGroup and five reusable rows.
                // Its SetData updates their heights and lays out all active children.
                var template = ___slots[0];
                while (___slots.Count < units.Count)
                {
                    var row = Object.Instantiate(template, template.transform.parent, false);
                    row.gameObject.SetActive(false);
                    ___slots.Add(row);
                    restore.Add(() =>
                    {
                        ___slots.Remove(row);
                        if (row != null) Object.Destroy(row.gameObject);
                    });
                }
            }
        }

        [HarmonyPatch(typeof(BattleUnitInfoManagerUI), nameof(BattleUnitInfoManagerUI.Initialize))]
        private static class PartyProfiles
        {
            private static void Postfix(BattleUnitInfoManagerUI __instance, Transform ___allyPanel)
            {
                var rows = __instance.allyarray;
                if (!RaidBattle.Active || rows != __instance.allyProfileArray || rows.Length <= 5 ||
                    !(___allyPanel is RectTransform panel)) return;
                var bars = panel.GetComponent<RaidHealthBars>();
                if (bars == null)
                {
                    bars = panel.gameObject.AddComponent<RaidHealthBars>();
                    restore.Add(() =>
                    {
                        if (bars == null) return;
                        bars.enabled = false;
                        Object.Destroy(bars);
                    });
                }
                bars.Bind(rows);
            }

            private static void Prefix(BattleUnitInfoManagerUI __instance, IList<BattleUnitModel> unitList)
            {
                if (!RaidBattle.Active) return;
                // Raids use the invitation layout (player on the right).
                var original = __instance.allyProfileArray;
                int count = unitList.Where(u => u.faction == Faction.Player).Select(u => u.index + 1).DefaultIfEmpty().Max();
                if (count <= original.Length || original.Length == 0) return;
                var profiles = new List<BattleCharacterProfileUI>(original);
                var top = original.OrderByDescending(s => ((RectTransform)s.transform).anchoredPosition.y).First();
                var rect = (RectTransform)top.transform;
                for (int i = original.Length; i < count; i++)
                {
                    var clone = Object.Instantiate(top, rect.parent, false);
                    ((RectTransform)clone.transform).anchoredPosition = rect.anchoredPosition + Vector2.up * (64f * (i + 1 - original.Length));
                    clone.gameObject.SetActive(false);
                    profiles.Add(clone);
                }
                var expanded = profiles.ToArray();
                __instance.allyProfileArray = expanded;
                restore.Add(() =>
                {
                    if (__instance != null && __instance.allyProfileArray == expanded)
                        __instance.allyProfileArray = original;
                    if (__instance != null && __instance.allyarray == expanded)
                        __instance.allyarray = original;
                    foreach (var added in profiles.Skip(original.Length))
                        if (added != null) Object.Destroy(added.gameObject);
                });
            }
        }

        [HarmonyPatch(typeof(BattleEmotionCoinUI), nameof(BattleEmotionCoinUI.Init))]
        private static class CoinTargets
        {
            private static void Prefix(BattleEmotionCoinUI __instance)
            {
                if (!RaidBattle.Active) return;
                var original = __instance.librarian;
                int count = BattleObjectManager.instance.GetAliveList(Faction.Player).Count;
                if (count <= original.Length || original.Length == 0) return;
                var targets = new List<BattleEmotionCoinUI.BattleEmotionCoinData>(original);
                var top = original.OrderByDescending(s => s.target.anchoredPosition.y).First();
                for (int i = original.Length; i < count; i++)
                {
                    var target = Object.Instantiate(top.target, top.target.parent, false);
                    target.anchoredPosition = top.target.anchoredPosition + Vector2.up * (64f * (i + 1 - original.Length));
                    targets.Add(new BattleEmotionCoinUI.BattleEmotionCoinData
                    {
                        target = target, cosFactor = top.cosFactor, sinFactor = top.sinFactor
                    });
                }
                var expanded = targets.ToArray();
                __instance.librarian = expanded;
                restore.Add(() =>
                {
                    if (__instance != null && __instance.librarian == expanded) __instance.librarian = original;
                    foreach (var added in targets.Skip(original.Length))
                        if (added.target != null) Object.Destroy(added.target.gameObject);
                });
            }
        }

        [HarmonyPatch(typeof(BattleUnitTargetArrowManagerUI), "ShowTargetLines")]
        private static class TargetArrows
        {
            private static void Prefix(BattleUnitTargetArrowManagerUI __instance, List<BattleUnitTargetArrowUI> arrows,
                int flag, List<BattleUnitTargetArrowData> ___TargetListData)
            {
                if (!RaidBattle.Active) return;
                int required = 0;
                foreach (var line in ___TargetListData)
                {
                    if (flag == 2)
                    {
                        if (line.isPairing) required++;
                    }
                    else if (line.faction == (flag == 3 ? Faction.Player : Faction.Enemy))
                        required += 1 + (line.SubTargetDices == null ? 0 : line.SubTargetDices.Count);
                }
                var prefab = flag == 2 ? __instance.parryingArrowPrefab : __instance.targetArrowPrefab;
                while (arrows.Count < required)
                {
                    var extra = Object.Instantiate(prefab, __instance.transform, false);
                    extra.gameObject.SetActive(false);
                    arrows.Add(extra);
                    restore.Add(() =>
                    {
                        arrows.Remove(extra);
                        if (extra != null) Object.Destroy(extra.gameObject);
                    });
                }
            }
        }
    }
}
