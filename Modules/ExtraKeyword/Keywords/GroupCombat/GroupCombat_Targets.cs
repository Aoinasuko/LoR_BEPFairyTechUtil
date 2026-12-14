using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;
using SubTarget = BattlePlayingCardDataInUnitModel.SubTarget;

namespace BEPKeywordSet
{
    internal static class GroupCombat_Targets
    {
        private sealed class Selection
        {
            internal List<SubTarget> Targets = new List<SubTarget>();
            internal bool Locked;
        }

        // The same card can be equipped again, even within a Scene. The choices belong
        // to this assignment. Native subTargets are reserved for mass attacks and TeamNear.
        private static readonly ConditionalWeakTable<BattlePlayingCardDataInUnitModel, Selection> Selections =
            new ConditionalWeakTable<BattlePlayingCardDataInUnitModel, Selection>();
        private static readonly List<SubTarget> Empty = new List<SubTarget>();

        internal static List<SubTarget> GetTargets(BattlePlayingCardDataInUnitModel action)
        {
            int limit = Limit(action);
            if (limit == 0) return Empty;
            var selection = Selections.GetOrCreateValue(action);
            if (!selection.Locked)
                Update(action, selection, limit);
            return selection.Targets;
        }

        private static int Limit(BattlePlayingCardDataInUnitModel action) =>
            action?.owner == null || action.target == null ? 0 : PageLimit(action.card);

        internal static int PageLimit(BattleDiceCardModel page)
        {
            int count = GroupCombat_Ability.Count(page);
            if (count <= 0) return 0;
            var spec = page.GetSpec();
            return (spec.Ranged == CardRange.Near || spec.Ranged == CardRange.Far) && spec.affection != CardAffection.TeamNear ? count : 0;
        }

        internal static bool SetTargets(BattlePlayingCardDataInUnitModel action, List<SubTarget> picks)
        {
            int limit = Limit(action);
            if (limit == 0) return false;
            var selection = Selections.GetOrCreateValue(action);
            if (selection.Locked) return false;
            // Reuse Tab's validation and fill any remaining places in the usual order.
            selection.Targets = Choose(GetOptions(action), picks, limit, advance: false);
            return selection.Targets.Exists(t => picks.Exists(p => p.target == t.target && p.targetSlotOrder == t.targetSlotOrder));
        }

        private static List<List<SubTarget>> GetOptions(BattlePlayingCardDataInUnitModel action)
        {
            var options = new List<List<SubTarget>>();
            foreach (var unit in BattleObjectManager.instance.GetAliveList_opponent(action.owner.faction))
            {
                if (unit == action.target || unit.speedDiceResult == null || unit.cardSlotDetail?.cardAry == null)
                    continue;
                int slots = Math.Min(unit.speedDiceResult.Count, unit.cardSlotDetail.cardAry.Count);
                var dice = new List<SubTarget>();
                for (int slot = 0; slot < slots; slot++)
                {
                    if (!unit.speedDiceResult[slot].isControlable ||
                        (slot == unit.speedDiceResult.Count - 1 && !unit.IsTargetable_theLast()) ||
                        !BattleUnitModel.IsTargetableUnit(action.card, action.owner, unit, slot)) continue;
                    dice.Add(new SubTarget { target = unit, targetSlotOrder = slot });
                }
                if (dice.Count > 0) options.Add(dice);
            }
            return options;
        }

        private static void Update(BattlePlayingCardDataInUnitModel action, Selection selection, int limit, bool advance = false)
        {
            var options = GetOptions(action);
            selection.Targets = Choose(options, selection.Targets, limit, advance);
        }

        internal static List<SubTarget> Choose(List<List<SubTarget>> options, List<SubTarget> previous, int limit, bool advance)
        {
            int count = Math.Min(limit, options.Count);
            var units = new List<int>(count);
            var slots = new int[options.Count];
            for (int unit = 0; unit < options.Count && units.Count < count; unit++)
            {
                var dice = options[unit];
                var old = previous.Find(x => x.target == dice[0].target);
                if (old == null) continue;
                int slot = dice.FindIndex(x => x.targetSlotOrder == old.targetSlotOrder);
                if (slot < 0) continue;
                units.Add(unit);
                slots[unit] = slot;
            }
            for (int unit = 0; units.Count < count; unit++)
                if (!units.Contains(unit)) units.Add(unit);
            units.Sort();

            // Increment a single position, then reset its suffix. This visits every
            // combination of distinct opponents and their dice without building them all.
            if (advance)
            {
                int position = count - 1;
                for (; position >= 0; position--)
                {
                    int unit = units[position];
                    if (++slots[unit] < options[unit].Count) break;
                    if (unit + 1 <= options.Count - (count - position))
                    {
                        units[position] = unit + 1;
                        slots[unit + 1] = 0;
                        break;
                    }
                }
                for (int i = position + 1; i < count; i++)
                {
                    units[i] = i == 0 ? 0 : units[i - 1] + 1;
                    slots[units[i]] = 0;
                }
            }

            var chosen = new List<SubTarget>(count);
            foreach (int unit in units) chosen.Add(options[unit][slots[unit]]);
            return chosen;
        }

        [HarmonyPatch(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.ArrangeCardOrder))]
        private static class Patch_LockSelection
        {
            private static void Prefix(BattlePlayingCardSlotDetail __instance)
            {
                foreach (var action in __instance.cardAry)
                {
                    int limit = Limit(action);
                    if (limit == 0) continue;
                    var selection = Selections.GetOrCreateValue(action);
                    if (selection.Locked) continue;
                    Update(action, selection, limit);
                    selection.Locked = true;
                }
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.AddCard))]
        private static class Patch_AutomaticRedirect
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var canRedirect = AccessTools.Method(typeof(BattleUnitModel), nameof(BattleUnitModel.CanChangeAttackTarget));
                var self = AccessTools.Field(typeof(BattlePlayingCardSlotDetail), "_self");
                foreach (var instruction in instructions)
                {
                    yield return instruction;
                    if (!instruction.Calls(canRedirect)) continue;
                    // AddCard has now resolved the actual AI slot, including skipped or broken dice.
                    yield return new CodeInstruction(OpCodes.Ldarg_S, (byte)4); // isEnemyAuto
                    yield return new CodeInstruction(OpCodes.Ldarg_2);          // target
                    yield return new CodeInstruction(OpCodes.Ldarg_3);          // targetSlot
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld, self);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Patch_AutomaticRedirect), nameof(AllowRedirect)));
                }
            }

            private static bool AllowRedirect(bool allowed, bool isEnemyAuto, BattleUnitModel target, int targetSlot, BattleUnitModel attacker)
            {
                if (!allowed || !isEnemyAuto) return allowed;
                var slots = target.cardSlotDetail.cardAry;
                if (targetSlot < 0 || targetSlot >= slots.Count) return true;
                // This die can already clash as a secondary target. Its automatic
                // assignment must not promote it over the player's chosen main target.
                return !GetTargets(slots[targetSlot]).Exists(sub => sub.target == attacker && sub.targetSlotOrder == attacker.cardOrder);
            }
        }

        internal static bool TrySwitch(BattleManagerUI manager)
        {
            var stage = Singleton<StageController>.Instance;
            var hand = manager.ui_unitCardsInHand;
            if (stage.Phase != StageController.StagePhase.ApplyLibrarianCardPhase || hand == null ||
                hand.IsCardSelected() || manager.selectedEnemyDice != null) return false;
            var die = manager.selectedAllyDice ?? hand.OnPointerOverInSpeedDice;
            if (die == null || die.view.model.faction != Faction.Player || !die.view.model.IsControlable()) return false;
            var action = die.CardInDice;
            int limit = Limit(action);
            if (limit == 0 || !action.owner.speedDiceResult[die.OrderOfDice].isControlable) return false;
            var popups = SingletonBehavior<UI.UIPopupWindowManager>.Instance;
            if (popups != null && popups.popupPanels != null && popups.AllCheckOpen()) return false;

            var selection = Selections.GetOrCreateValue(action);
            Update(action, selection, limit, advance: true);
            if (selection.Targets.Count == 0) return false;
            manager.ui_TargetArrow.UpdateTargetList();
            die.ClearTargetArrows();
            if (manager.selectedAllyDice != die)
                manager.ui_TargetArrow.ShowArrowsOf(action.owner, die.OrderOfDice);
            var panel = stage.AllyFormationDirection == Direction.RIGHT ? manager.ui_unitInformationPlayer : manager.ui_unitInformation;
            panel.OpenUnitInformationByDice(action.owner, manager.selectedAllyDice == die, die.OrderOfDice);
            return true;
        }
    }
}
