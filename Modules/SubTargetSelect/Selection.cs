using System.Collections.Generic;
using BEPKeywordSet;
using LOR_DiceSystem;
using SubTarget = BattlePlayingCardDataInUnitModel.SubTarget;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PackageChecks")]

namespace BEPFTU.SubTargetSelect
{
    // One hand is targeting at a time. Keep these choices separate from the page
    // already occupying the source die until the replacement has been accepted.
    internal static class Selection
    {
        private static BattleUnitModel owner;
        private static BattleDiceCardModel page;
        private static int sourceSlot;
        private static readonly List<SubTarget> picks = new List<SubTarget>();
        internal static IReadOnlyList<SubTarget> Picks => picks;

        internal static bool IsMass(BattleDiceCardModel card)
        {
            var range = card.GetSpec().Ranged;
            return range == CardRange.FarArea || range == CardRange.FarAreaEach;
        }

        internal static int Limit(BattleDiceCardModel card) =>
            IsMass(card) ? int.MaxValue : BattleFeatureHooks.GroupTargetLimit(card);

        internal static bool CanSelect(BattleUnitModel unit, int slot) =>
            unit?.speedDiceResult != null && unit.cardSlotDetail?.cardAry != null &&
            slot >= 0 && slot < unit.speedDiceResult.Count && slot < unit.cardSlotDetail.cardAry.Count &&
            unit.speedDiceResult[slot].isControlable && unit.IsTargetable(null) &&
            (slot != unit.speedDiceResult.Count - 1 || unit.IsTargetable_theLast());

        internal static bool Matches(BattleUnitModel actor, BattleDiceCardModel card) =>
            owner != null && owner == actor && page == card && sourceSlot == actor.cardOrder;

        internal static void Toggle(BattleUnitModel actor, BattleDiceCardModel card, BattleUnitModel unit, int slot, int limit)
        {
            if (limit <= 0) return;
            if (!Matches(actor, card))
            {
                picks.Clear();
                owner = actor;
                page = card;
                sourceSlot = actor.cardOrder;
            }
            var old = picks.Find(p => p.target == unit);
            if (old != null)
            {
                picks.Remove(old);
                if (old.targetSlotOrder == slot) return;
            }
            // At the Group Combat cap the newest click replaces the oldest choice.
            if (picks.Count == limit) picks.RemoveAt(0);
            picks.Add(new SubTarget { target = unit, targetSlotOrder = slot });
        }

        internal static bool Apply(BattlePlayingCardDataInUnitModel action)
        {
            if (action?.target == null || !Matches(action.owner, action.card) || action.slotOrder != sourceSlot) return false;
            picks.RemoveAll(p => p.target == action.target || !CanSelect(p.target, p.targetSlotOrder));
            if (picks.Count == 0) return false;
            if (!IsMass(page)) return BattleFeatureHooks.SetGroupTargets?.Invoke(action, picks) == true;

            // Let AddCard determine the affected units, including passive overrides.
            // Leave every unselected die and the game's random draws untouched.
            if (action.subTargets == null) return false;
            picks.RemoveAll(p => !action.subTargets.Exists(t => t.target == p.target));
            foreach (var sub in action.subTargets)
            {
                var pick = picks.Find(p => p.target == sub.target);
                if (pick != null) sub.targetSlotOrder = pick.targetSlotOrder;
            }
            return picks.Count != 0;
        }

        internal static void Clear()
        {
            owner = null;
            page = null;
            picks.Clear();
        }
    }
}
