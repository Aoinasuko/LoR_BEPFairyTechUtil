using System.Collections.Generic;
using HarmonyLib;
using LOR_DiceSystem;
using Card = BattlePlayingCardDataInUnitModel;
using SubTarget = BattlePlayingCardDataInUnitModel.SubTarget;

namespace BEPKeywordSet
{
    internal static partial class GroupCombat_Battle
    {
        private static readonly Dictionary<Card, List<SubTarget>> Groups = new Dictionary<Card, List<SubTarget>>();

        private static bool CanAct(BattleUnitModel unit) =>
            !unit.IsDead() && !unit.IsExtinction() && !unit.IsBreakLifeZero();

        private static bool HasSlot(BattleUnitModel unit, int slot) =>
            unit != null && !unit.IsDead() && !unit.IsExtinction() && slot >= 0 &&
            unit.speedDiceResult != null && slot < unit.speedDiceResult.Count &&
            unit.cardSlotDetail?.cardAry != null && slot < unit.cardSlotDetail.cardAry.Count;

        internal static Card GetClashPage(Card action, SubTarget sub)
        {
            if (action?.owner == null || sub == null || !HasSlot(sub.target, sub.targetSlotOrder) ||
                sub.target.speedDiceResult[sub.targetSlotOrder].breaked || !CanAct(sub.target) || !CanAct(action.owner)) return null;
            var other = sub.target.cardSlotDetail.cardAry[sub.targetSlotOrder];
            if (other?.card == null || other.isDestroyed || other.cardBehaviorQueue.Count == 0) return null;
            var spec = other.card.GetSpec();
            if (spec.Ranged == CardRange.FarArea || spec.Ranged == CardRange.FarAreaEach) return null;
            if (other.target == action.owner && other.targetSlotOrder == action.slotOrder) return other;
            if (spec.affection == CardAffection.TeamNear)
                return other.subTargets.Exists(s => s.target == action.owner && s.targetSlotOrder == action.slotOrder) ? other : null;
            return action.owner.CanChangeAttackTarget(sub.target, action.slotOrder, sub.targetSlotOrder) ? other : null;
        }

        private static void AimAtGroup(Card opponent, Card group)
        {
            if (opponent.target == group.owner && opponent.targetSlotOrder == group.slotOrder) return;
            if (opponent.GetCardAffection() == CardAffection.TeamNear)
            {
                // The native multi-target page returns to its previous main target after this clash.
                var matched = opponent.subTargets.Find(sub => sub.target == group.owner && sub.targetSlotOrder == group.slotOrder);
                opponent.subTargets.Remove(matched);
                opponent.subTargets.Add(new SubTarget { target = opponent.target, targetSlotOrder = opponent.targetSlotOrder });
            }
            opponent.target = group.owner;
            opponent.targetSlotOrder = group.slotOrder;
        }

        [HarmonyPatch(typeof(StageController), "ArrangeCardsPhase")]
        private static class Patch_Arrange
        {
            private static void Postfix(StageController __instance)
            {
                Groups.Clear();
                foreach (var card in __instance.GetAllCards())
                {
                    if (GroupCombat_Ability.Count(card.card) <= 0) continue;
                    var targets = GroupCombat_Targets.GetTargets(card);
                    if (targets.Count > 0) Groups.Add(card, new List<SubTarget>(targets));
                }
            }
        }

        private static void PromoteSurvivingTargets()
        {
            foreach (var group in Groups)
            {
                var card = group.Key;
                if (card.target != null && !card.target.IsDead() && !card.target.IsExtinction()) continue;
                var next = group.Value.Find(sub => HasSlot(sub.target, sub.targetSlotOrder));
                if (next == null) continue;
                var opponent = GetClashPage(card, next);
                if (opponent != null) AimAtGroup(opponent, card);
                card.target = next.target;
                card.targetSlotOrder = next.targetSlotOrder;
                group.Value.Remove(next);
            }
        }

        [HarmonyPatch(typeof(StageController), "ActivateStartBattleEffectPhase")]
        private static class Patch_MainBeforeStartEffects
        {
            private static void Prefix() => PromoteSurvivingTargets();
        }

        [HarmonyPatch(typeof(StageController), "SetCurrentDiceActionPhase")]
        private static class Patch_NextAction
        {
            private static void Prefix() => PromoteSurvivingTargets();

            private static void Postfix(StageController __instance)
            {
                if (Groups.Count == 0 || __instance.Phase != StageController.StagePhase.CheckFarAreaPlay) return;
                // A fast secondary opponent may otherwise attack one-sidedly before the main clash.
                // Leave its assigned page in the stage list so death, stagger and mass attacks still affect it.
                var cards = __instance.GetAllCards();
                Card firstGroup = null;
                var reserved = new HashSet<Card>();
                foreach (var card in cards)
                {
                    if (!Groups.TryGetValue(card, out var targets)) continue;
                    if (firstGroup == null) firstGroup = card;
                    foreach (var sub in targets)
                    {
                        var opponent = GetClashPage(card, sub);
                        if (opponent != null) reserved.Add(opponent);
                    }
                }
                foreach (var opponent in reserved)
                {
                    var unit = opponent.owner;
                    if (unit.currentDiceAction == opponent)
                        unit.currentDiceAction = cards.Find(card => card.owner == unit && !reserved.Contains(card));
                }
                // Opposing groups can reserve one another. Break the cycle in the game's initiative order.
                if (firstGroup != null && !cards.Exists(card => card == card.owner.currentDiceAction))
                    firstGroup.owner.currentDiceAction = firstGroup;
            }
        }

        [HarmonyPatch(typeof(StageController), nameof(StageController.EndBattle))]
        private static class Patch_EndBattle
        {
            private static void Prefix() => Groups.Clear();
        }
    }
}
