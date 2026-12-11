using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class GroupCombat_PresentationArrows
    {
        private sealed class Links
        {
            internal readonly HashSet<(Transform, Transform)> SubTargets = new HashSet<(Transform, Transform)>();
            internal readonly List<BattleUnitTargetArrowData> Redirects = new List<BattleUnitTargetArrowData>();
        }

        private static readonly ConditionalWeakTable<BattleUnitTargetArrowManagerUI, Links> ByManager =
            new ConditionalWeakTable<BattleUnitTargetArrowManagerUI, Links>();
        private static readonly ConditionalWeakTable<AnimationCurve, AnimationCurve> Dashed =
            new ConditionalWeakTable<AnimationCurve, AnimationCurve>();

        [HarmonyPatch(typeof(BattleUnitTargetArrowManagerUI), nameof(BattleUnitTargetArrowManagerUI.UpdateTargetListData))]
        private static class Patch_TargetList
        {
            private static void Postfix(BattleUnitTargetArrowManagerUI __instance, List<BattleUnitTargetArrowData> ___TargetListData,
                List<BattleUnitTargetArrowUI> ___allyList, List<BattleUnitTargetArrowUI> ___enemyList,
                List<BattleUnitTargetArrowUI> ___parryingList)
            {
                var links = ByManager.GetOrCreateValue(__instance);
                links.SubTargets.Clear();
                links.Redirects.Clear();
                int originals = ___TargetListData.Count;
                for (int i = 0; i < originals; i++)
                {
                    var source = ___TargetListData[i];
                    var action = source.Dice.CardInDice;
                    if (GroupCombat_Ability.Count(action?.card) <= 0) continue;
                    foreach (var sub in GroupCombat_Targets.GetTargets(action))
                    {
                        var die = sub.target.view.speedDiceSetterUI.GetSpeedDiceByIndex(sub.targetSlotOrder);
                        if (die == null) continue;
                        bool clash = GroupCombat_Battle.GetClashPage(action, sub) != null;
                        var line = new BattleUnitTargetArrowData {
                            Dice = source.Dice, TargetDice = die, faction = source.faction,
                            heightIdx = source.heightIdx + 1, isPairing = clash
                        };
                        links.SubTargets.Add((source.Dice.transform, die.transform));
                        if (clash)
                        {
                            // The native clash-only toggle draws a reciprocal pair just once,
                            // and may pick the opposing arrow as its representative.
                            var reverse = ___TargetListData.Find(other => other.Dice == die && other.TargetDice == source.Dice);
                            if (reverse != null)
                            {
                                reverse.isPairing = true;
                                links.SubTargets.Add((die.transform, source.Dice.transform));
                            }
                            else links.Redirects.Add(line);
                        }
                        ___TargetListData.Add(line);
                    }
                }
                if (links.SubTargets.Count == 0) return;

                // The overview toggles index three fixed-size pools, unlike hover arrows.
                int allies = 0, enemies = 0, clashes = 0;
                foreach (var line in ___TargetListData)
                {
                    int count = 1 + line.SubTargetDices.Count;
                    if (line.faction == Faction.Player) allies += count;
                    else enemies += count;
                    if (line.isPairing) clashes++;
                }
                Grow(___allyList, allies, __instance.targetArrowPrefab, __instance.transform);
                Grow(___enemyList, enemies, __instance.targetArrowPrefab, __instance.transform);
                Grow(___parryingList, clashes, __instance.parryingArrowPrefab, __instance.transform);
            }

            private static void Grow(List<BattleUnitTargetArrowUI> pool, int required, BattleUnitTargetArrowUI template, Transform parent)
            {
                while (pool.Count < required)
                {
                    var arrow = Object.Instantiate(template, parent);
                    arrow.SetActive(false);
                    pool.Add(arrow);
                }
            }
        }

        // ShowArrowsOf expects each incoming clash to have a reciprocal *main*
        // target. A speed redirect into a sub-target does not change that assignment.
        [HarmonyPatch(typeof(BattleUnitTargetArrowManagerUI), nameof(BattleUnitTargetArrowManagerUI.ShowArrowsOf))]
        private static class Patch_ShowIncoming
        {
            private static readonly MethodInfo Draw = AccessTools.Method(typeof(BattleUnitTargetArrowManagerUI), "DrawArrow");

            private static void Postfix(BattleUnitTargetArrowManagerUI __instance, BattleUnitModel unit, int diceIdx,
                bool istargetarrow, List<BattleUnitTargetArrowUI> ___parryingArrowList)
            {
                if (!ByManager.TryGetValue(__instance, out var links) || links.Redirects.Count == 0 || unit == null ||
                    !Singleton<StageController>.Instance.IsVisibleEnemyTarget()) return;
                var inspected = unit.view.speedDiceSetterUI.GetSpeedDiceByIndex(diceIdx);
                foreach (var line in links.Redirects)
                {
                    if (line.TargetDice != inspected) continue;
                    var from = line.Dice.transform;
                    var to = inspected.transform;
                    if (!___parryingArrowList.Exists(arrow => arrow.isActive && arrow.StartDicetransform == from && arrow.EndDicetransform == to))
                        Draw.Invoke(__instance, new object[] { from, to, line.faction, true, istargetarrow, line.heightIdx });
                }
            }
        }

        [HarmonyPatch]
        private static class Patch_DashedLine
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var type = typeof(BattleUnitTargetArrowUI);
                yield return AccessTools.Method(type, nameof(BattleUnitTargetArrowUI.InitSelect));
                yield return AccessTools.Method(type, nameof(BattleUnitTargetArrowUI.InitTargetArrow));
                yield return AccessTools.Method(type, nameof(BattleUnitTargetArrowUI.InitSwitch));
                yield return AccessTools.Method(type, nameof(BattleUnitTargetArrowUI.InitParryingSelect));
                yield return AccessTools.Method(type, nameof(BattleUnitTargetArrowUI.InitParryingSwitch));
            }

            private static void Postfix(BattleUnitTargetArrowUI __instance, Transform from, Transform to, MethodBase __originalMethod)
            {
                var manager = SingletonBehavior<BattleManagerUI>.Instance.ui_TargetArrow;
                if (!ByManager.TryGetValue(manager, out var links) || !links.SubTargets.Contains((from, to))) return;
                AnimationCurve width;
                switch (__originalMethod.Name)
                {
                    case nameof(BattleUnitTargetArrowUI.InitSwitch): width = manager.thinWidth; break;
                    case nameof(BattleUnitTargetArrowUI.InitParryingSwitch): width = manager.ParryingThinWidth; break;
                    case nameof(BattleUnitTargetArrowUI.InitParryingSelect): width = manager.ParryingThcikWidth; break;
                    default: width = manager.thickWidth; break;
                }
                __instance.lineRenderer.widthCurve = Dashed.GetValue(width, MakeDashes);
            }

            // Ruina samples the arrow at 50 vertices. Leave adjacent vertices at zero
            // width to create real gaps while preserving the animated color and arrowheads.
            private static AnimationCurve MakeDashes(AnimationCurve width)
            {
                var keys = new Keyframe[50];
                for (int i = 0; i < keys.Length; i++)
                {
                    float t = i / (float)(keys.Length - 1);
                    keys[i] = new Keyframe(t, i % 7 < 4 ? width.Evaluate(t) : 0f);
                }
                return new AnimationCurve(keys);
            }
        }
    }
}
