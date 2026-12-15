using System;
using System.Collections.Generic;
using DeviceOfHermes;
using LOR_DiceSystem;

namespace BEPFTU.SimulationBattle
{
    internal sealed class OpponentCombatScore
    {
        private readonly List<BattleUnitModel> units;
        private readonly Dictionary<BattleUnitModel, List<DiceBehaviour>> responses =
            new Dictionary<BattleUnitModel, List<DiceBehaviour>>();

        internal OpponentCombatScore(List<BattleUnitModel> units, BattleUnitModel owner)
        {
            this.units = units;
            foreach (var unit in units)
            {
                if (unit.faction == owner.faction || unit.IsBreakLifeZero()) continue;
                double best = 0;
                foreach (var page in unit.allyCardDetail.GetHand())
                {
                    if (page.GetSpec().Ranged == CardRange.Instance || page.GetCost() > unit.PlayPoint - unit.cardSlotDetail.ReservedPlayPoint ||
                        page.GetSpec().emotionLimit > unit.emotionDetail.EmotionLevel || page.IsOnlyAllyUnit()) continue;
                    double strength = 0;
                    foreach (var die in page.GetBehaviourList())
                        if (die.Type != BehaviourType.Standby) strength += (die.Min + die.Dice) * 0.5;
                    if (strength <= best) continue;
                    best = strength;
                    responses[unit] = page.GetBehaviourList();
                }
            }
        }

        // Normal pages use a bounded roll forecast. It uses its own common seeds so
        // evaluating a second face cannot alter the first face's rolls or game RNG.
        internal double Calculate(BattleUnitModel owner, int slot, DiceCardXmlInfo card,
            BattleUnitModel target, int targetSlot)
        {
            double score = Against(owner, slot, card, target, targetSlot);
            bool wide = card.Spec.Ranged == CardRange.FarArea || card.Spec.Ranged == CardRange.FarAreaEach;
            if (wide && card.Spec.affection != CardAffection.Passive || card.Spec.affection == CardAffection.TeamNear)
            {
                foreach (var sub in units)
                {
                    if (sub == target || sub == owner || sub.speedDiceResult.Count == 0 || !sub.IsTargetable(owner) ||
                        card.Spec.affection != CardAffection.All && sub.faction == owner.faction) continue;
                    // The game rolls a random slot for each secondary target.
                    int count = Math.Min(sub.speedDiceResult.Count, sub.cardSlotDetail.cardAry.Count);
                    for (int i = 0; i < count; i++) score += Against(owner, slot, card, sub, i) / count;
                }
            }
            return Math.Max(0, score + Support(card, owner, target, target.faction == owner.faction) +
                Math.Max(-2, Math.Min(card.Priority, 5)) * 0.08);
        }

        private double Against(BattleUnitModel owner, int slot, DiceCardXmlInfo card, BattleUnitModel target, int targetSlot)
        {
            var dice = card.DiceBehaviourList;
            bool friendly = target.faction == owner.faction;
            int speed = owner.speedDiceResult[slot].value;
            var action = target.cardSlotDetail.cardAry[targetSlot];
            bool wide = card.Spec.Ranged == CardRange.FarArea || card.Spec.Ranged == CardRange.FarAreaEach;
            bool clash = !friendly && action != null && (wide || action.target == owner && action.targetSlotOrder == slot ||
                speed > target.speedDiceResult[targetSlot].value && target.isTauntable);
            var against = clash ? action.card?.GetBehaviourList() : null;
            bool probable = !friendly && action == null && !target.speedDiceResult[targetSlot].breaked &&
                responses.TryGetValue(target, out against);
            var strength = owner.bufListDetail.GetKewordBufStack(KeywordBuf.Strength) - owner.bufListDetail.GetKewordBufStack(KeywordBuf.Weak);
            var endurance = owner.bufListDetail.GetKewordBufStack(KeywordBuf.Endurance) - owner.bufListDetail.GetKewordBufStack(KeywordBuf.Disarm);
            var hpRates = new float[dice.Count];
            var bpRates = new float[dice.Count];
            for (int i = 0; i < dice.Count; i++)
            {
                if (dice[i].Type != BehaviourType.Atk) continue;
                hpRates[i] = BookModel.GetResistRate(target.GetResistHP(dice[i].Detail));
                bpRates[i] = BookModel.GetResistRate(target.GetResistBP(dice[i].Detail));
            }
            double score = 0;
            uint rng = 912163u;
            for (int trial = 0; trial < 12; trial++)
            {
                double damage = 0, stagger = 0, prevented = 0;
                // Mix an unanswered attack with a plausible response while player dice are still empty.
                var reply = probable && trial % 2 == 0 ? null : against;
                for (int i = 0; i < dice.Count; i++)
                {
                    var die = dice[i];
                    int roll = Roll(die, ref rng) + (die.Type == BehaviourType.Atk ? strength : endurance);
                    var foe = reply != null && i < reply.Count ? reply[i] : null;
                    int opp = foe == null ? 0 : Roll(foe, ref rng);
                    if (card.Spec.Ranged == CardRange.FarArea && reply != null)
                    {
                        opp = 0;
                        foreach (var dieAgainst in reply)
                            if (dieAgainst.Type != BehaviourType.Standby) opp += Roll(dieAgainst, ref rng);
                    }
                    if (die.Type == BehaviourType.Atk)
                    {
                        if (roll <= opp) continue;
                        int dealt = Math.Max(0, roll - (!wide && foe != null && foe.Detail == BehaviourDetail.Guard ? opp : 0));
                        damage += dealt * hpRates[i];
                        stagger += dealt * bpRates[i];
                        if (foe?.Type == BehaviourType.Atk) prevented += opp;
                    }
                    else
                    {
                        // Unopposed defensive dice and counters remain available for later attacks.
                        prevented += foe?.Type == BehaviourType.Atk ? Math.Min(roll, opp) : roll * 0.44;
                        if (foe != null && die.Detail == BehaviourDetail.Guard) stagger += Math.Max(0, roll - opp);
                    }
                }
                if (friendly) score -= damage + stagger * 0.4;
                else
                {
                    score += Math.Min(target.hp, damage) + Math.Min(target.breakDetail.breakGauge, stagger) * 0.45;
                    if (damage >= target.hp && damage > 0) score += 14;
                    if (stagger >= target.breakDetail.breakGauge && target.breakDetail.breakGauge > 0) score += 7;
                }
                score += prevented * 0.8;
            }
            score /= 12;
            if (!friendly && dice.Count > 0)
                score += 1.8 * (1 - Math.Min(1, target.hp / Math.Max(1, target.MaxHp))) +
                    (target.speedDiceResult[targetSlot].breaked ? 0.5 : 0) + Math.Min(0.45, Math.Max(0, speed - target.speedDiceResult[targetSlot].value) * 0.1);
            return score;
        }

        private static int Roll(DiceBehaviour die, ref uint rng)
        {
            rng = unchecked(rng * 1664525u + 1013904223u);
            int width = Math.Max(1, die.Dice - die.Min + 1);
            return die.Min + (int)((rng >> 8) % (uint)width);
        }

        private static double Support(DiceCardXmlInfo page, BattleUnitModel owner, BattleUnitModel target, bool friendly)
        {
            double points = 0;
            var keys = page.Keywords;
            if (keys != null)
            {
                if (keys.Contains("DrawCard_Keyword")) points += owner.allyCardDetail.Hand().Count < 5 ? 3.2 : 0.8;
                if (keys.Contains("Energy_Keyword")) points += owner.PlayPoint < owner.cardSlotDetail.GetMaxPlayPoint() ? 3.5 : 1.2;
                if (keys.Contains("Strength_Keyword") || keys.Contains("Endurance_Keyword"))
                    points += friendly ? target.speedDiceResult.Count * 2.5 : 2;
                if (keys.Contains("Protection_Keyword") || keys.Contains("BreakProtection_Keyword")) points += friendly ? 4 : 1.8;
            }
            // A legal allied instant with an effect but no dice can still be valuable.
            if (friendly && page.Spec.Ranged == CardRange.Instance && !string.IsNullOrEmpty(page.Script))
                points += 1.2 + target.speedDiceResult.Count * 0.6;
            return points;
        }
    }
}
