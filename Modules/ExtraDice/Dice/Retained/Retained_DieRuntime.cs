using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    public sealed class BEPExtraDice_Retained : BEPExtraDice_Base
    {
        private sealed class Reserve
        {
            internal readonly List<BattleDiceBehavior> Dice = new List<BattleDiceBehavior>();
            internal BattleDiceCardModel Source;
        }

        private sealed class Combat
        {
            internal BattleDiceBehavior Selected;
            internal List<BattleDiceBehavior> Attached;
            internal BattlePlayingCardDataInUnitModel FirstClashCard;
            internal List<BattleDiceBehavior> RemainingAtEnd;
            internal readonly Dictionary<BattleDiceBehavior, ReuseSequence> Sequences =
                new Dictionary<BattleDiceBehavior, ReuseSequence>();

            internal ReuseSequence SequenceOf(BattleDiceBehavior die)
            {
                if (!Sequences.TryGetValue(die, out var sequence))
                {
                    sequence = new ReuseSequence();
                    sequence.Dice.Add(die);
                    Sequences.Add(die, sequence);
                }
                return sequence;
            }
        }

        private sealed class ReuseSequence
        {
            // Most reuses roll the same object. A melee die that beats a ranged
            // attack queues a new object sharing the original die abilities.
            internal readonly List<BattleDiceBehavior> Dice = new List<BattleDiceBehavior>();
            internal bool HeldBeforeUse;
            internal bool Qualified;
            internal bool Retired;
        }

        private static ConditionalWeakTable<BattleUnitModel, Reserve> reserves =
            new ConditionalWeakTable<BattleUnitModel, Reserve>();
        private static ConditionalWeakTable<BattlePlayingCardDataInUnitModel, Combat> combats =
            new ConditionalWeakTable<BattlePlayingCardDataInUnitModel, Combat>();

        private static bool IsRetained(BattleDiceBehavior die) => Retained_Die.IsRetained(die?.behaviourInCard);

        internal static void DiscardSceneDice(BattlePlayingCardDataInUnitModel card)
        {
            if (card == null) return;
            if (IsRetained(card.currentBehavior)) card.currentBehavior = null;
            if (IsRetained(card.currentBehaviorUI)) card.currentBehaviorUI = null;
            int count = card.cardBehaviorQueue.Count;
            for (int i = 0; i < count; i++)
            {
                var die = card.cardBehaviorQueue.Dequeue();
                if (!IsRetained(die)) card.cardBehaviorQueue.Enqueue(die);
            }
        }

        internal static void AppendReserveForDisplay(BattleUnitModel owner, List<BattleDiceBehavior> display)
        {
            if (owner == null || !reserves.TryGetValue(owner, out var reserve)) return;
            foreach (var die in reserve.Dice)
                if (!die.DiceDestroyed) display.Add(die);
        }

        internal static void Store(BattlePlayingCardDataInUnitModel card, BattleDiceBehavior die)
        {
            if (!IsRetained(die) || die.DiceDestroyed || card.isDestroyed || card.owner == null) return;
            var reserve = reserves.GetValue(card.owner, _ => new Reserve());
            if (!reserve.Dice.Contains(die))
            {
                if (reserve.Dice.Count == 0) reserve.Source = card.card;
                reserve.Dice.Add(die);
            }
        }

        internal static List<BattleDiceBehavior> AttachReserve(BattlePlayingCardDataInUnitModel card)
        {
            if (card?.owner == null || !reserves.TryGetValue(card.owner, out var reserve)) return null;
            reserves.Remove(card.owner);
            var dice = reserve.Dice;
            dice.RemoveAll(die => die.DiceDestroyed);
            if (dice.Count == 0) return null;

            // The clash log identifies dice on the receiving page by index.
            int index = card.card?.XmlData?.DiceBehaviourList?.Count ?? 0;
            foreach (var existing in card.cardBehaviorQueue) index = Math.Max(index, existing.Index + 1);
            foreach (var die in dice)
            {
                die.SetIndex(index++);
                die.isUsed = die.isBonusAttack = die.isBonusEvasion = die.winAgainstFarAtk = false;
                die.forbiddenBonusDice = die.breakState = die.passingEvasion = false;
                die.SetDamageRedution(0);
                die.SetBlocked(false);
                card.AddDice(die);
            }
            return dice;
        }

        internal static BattleKeepedCardDataInUnitModel CreateDefense(BattleUnitModel unit, BattleUnitModel attacker)
        {
            if (unit == null || !reserves.TryGetValue(unit, out var reserve) ||
                !reserve.Dice.Exists(die => !die.DiceDestroyed) || reserve.Source == null) return null;
            return new BattleKeepedCardDataInUnitModel(unit)
            {
                card = BattleDiceCardModel.CreatePlayingCard(reserve.Source.XmlData),
                target = attacker
            };
        }

        internal static void Begin(BattlePlayingCardDataInUnitModel card, bool deployReserve)
        {
            if (card?.owner == null) return;
            var combat = combats.GetValue(card, _ => new Combat());
            // A Group Combat page with an unopposed main target can enter its first clash on a secondary die.
            if (!deployReserve || combat.FirstClashCard != null || combat.Attached != null) return;
            combat.Attached = AttachReserve(card);
            if (combat.Attached != null)
                foreach (var die in combat.Attached) combat.SequenceOf(die).HeldBeforeUse = true;
        }

        // An on-use ability can add its own dice after Begin. Keep its new dice ahead
        // of the transferred dice when the game records the starting queue.
        internal static void OrderReserve(BattlePlayingCardDataInUnitModel card)
        {
            if (card == null || !combats.TryGetValue(card, out var combat) || combat.Attached == null) return;
            var queue = card.cardBehaviorQueue;
            var attached = combat.Attached;
            int index = card.card?.XmlData?.DiceBehaviourList?.Count ?? 0;
            int count = queue.Count;
            for (int i = 0; i < count; i++)
            {
                var die = queue.Dequeue();
                if (attached.Contains(die)) continue;
                index = Math.Max(index, die.Index + 1);
                queue.Enqueue(die);
            }
            // Some page scripts rebuild the whole native queue during OnUseCard.
            // An intact die previously held by this unit still belongs at its end.
            foreach (var die in attached)
            {
                if (die.card != card || die.DiceDestroyed) continue;
                die.SetIndex(index++);
                queue.Enqueue(die);
            }
            combat.Attached = null;
        }

        private static void Retire(BattlePlayingCardDataInUnitModel card, Combat combat, BattleDiceBehavior die)
        {
            if (die == null || !combat.Sequences.TryGetValue(die, out var sequence) || sequence.Retired) return;
            sequence.Retired = true;
            if (sequence.Dice.Exists(part => part.DiceDestroyed)) return;
            // A short clash can leave a previously held die queued or selected but
            // unrolled. Only those dice can return without earning retention again.
            if (!sequence.Qualified && (!sequence.HeldBeforeUse || sequence.Dice.Exists(part => part.isUsed))) return;
            // CopyAbilityAndStat binds the shared abilities to the most recent copy.
            Store(card, sequence.Dice[sequence.Dice.Count - 1]);
        }

        // Ruina advances only after the final bonus attack or evasion. Keep the
        // selection as well: a truncated counter clash can clear currentBehavior directly.
        private static void ObserveAdvance(BattlePlayingCardDataInUnitModel card)
        {
            if (!combats.TryGetValue(card, out var combat)) return;
            var previous = combat.Selected;
            combat.Selected = card.currentBehavior ?? card.currentBehaviorUI;
            if (!IsRetained(previous) || previous == combat.Selected || card.cardBehaviorQueue.Contains(previous)) return;
            if (combat.Sequences.TryGetValue(previous, out var sequence) && sequence.Dice.Count > 1)
            {
                if (sequence.Dice.Contains(combat.Selected)) return;
                foreach (var pending in card.cardBehaviorQueue)
                    if (sequence.Dice.Contains(pending)) return;
            }
            Retire(card, combat, previous);
        }

        private static List<BattleDiceBehavior> RemainingRetained(BattlePlayingCardDataInUnitModel card)
        {
            var remaining = new List<BattleDiceBehavior>();
            foreach (var die in card.cardBehaviorQueue)
                if (IsRetained(die)) remaining.Add(die);
            return remaining;
        }

        private static void Finish(BattlePlayingCardDataInUnitModel card)
        {
            if (card == null || !combats.TryGetValue(card, out var combat)) return;
            combats.Remove(card);
            Retire(card, combat, combat.Selected);

            // Death, stagger, or the attacking page running out can end a clash early.
            // Leave the game's unused ordinary counters in their original order.
            var queue = card.cardBehaviorQueue;
            var remaining = combat.RemainingAtEnd ?? RemainingRetained(card);
            if (remaining.Count == 0) return;
            foreach (var die in remaining) Retire(card, combat, die);
            // A repeating page can already have a fresh queue for its next combat.
            // Remove only the surviving entries belonging to the finished combat.
            int count = queue.Count;
            for (int i = 0; i < count; i++)
            {
                var die = queue.Dequeue();
                if (!remaining.Contains(die)) queue.Enqueue(die);
            }
        }

        internal static void BeginClashCard(BattlePlayingCardDataInUnitModel card, BattlePlayingCardDataInUnitModel first)
        {
            Begin(card, deployReserve: true);
            if (combats.TryGetValue(card, out var combat)) combat.FirstClashCard = first;
        }

        [HarmonyPatch(typeof(BattleParryingManager), nameof(BattleParryingManager.StartParrying))]
        private static class Patch_BeginClash
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel cardEnemy, BattlePlayingCardDataInUnitModel cardLibrarian)
            {
                BeginClashCard(cardEnemy, cardEnemy);
                BeginClashCard(cardLibrarian, cardEnemy);
            }
        }

        [HarmonyPatch(typeof(BattleOneSidePlayManager), nameof(BattleOneSidePlayManager.StartOneSidePlay))]
        private static class Patch_BeginAttack
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel card) => Begin(card, deployReserve: false);
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnParryingStart))]
        private static class Patch_ClashOrder
        {
            // Both sets of start-of-clash effects have run when the second callback returns.
            private static void Postfix(BattlePlayingCardDataInUnitModel card)
            {
                if (card == null || !combats.TryGetValue(card, out var combat) || combat.FirstClashCard == card) return;
                OrderReserve(combat.FirstClashCard);
                OrderReserve(card);
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.NextDice))]
        private static class Patch_NextDie
        {
            private static void Postfix(BattlePlayingCardDataInUnitModel __instance) => ObserveAdvance(__instance);
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.OnEventDiceAbility))]
        private static class Patch_ClashOutcome
        {
            private static void Prefix(BattleDiceBehavior __instance, DiceCardAbilityBase.DiceCardPassiveType dicePassiveType)
            {
                var card = __instance.card;
                if (!IsRetained(__instance) || card?.currentBehavior != __instance ||
                    !combats.TryGetValue(card, out var combat)) return;
                switch (dicePassiveType)
                {
                    case DiceCardAbilityBase.DiceCardPassiveType.WinParryingAtk:
                    case DiceCardAbilityBase.DiceCardPassiveType.WinParryingDfn:
                        // Stock unopposed defense has its own SuccessDefense notification.
                        if (combat.FirstClashCard != null) combat.SequenceOf(__instance).Qualified = true;
                        break;
                    case DiceCardAbilityBase.DiceCardPassiveType.SuccessAtk:
                        combat.SequenceOf(__instance).Qualified = true;
                        break;
                    case DiceCardAbilityBase.DiceCardPassiveType.AfterAction:
                    case DiceCardAbilityBase.DiceCardPassiveType.LoseParrying:
                    case DiceCardAbilityBase.DiceCardPassiveType.DrawParrying:
                        if (combat.Sequences.TryGetValue(__instance, out var sequence)) sequence.HeldBeforeUse = false;
                        break;
                }
            }
        }

        // Successful mass attacks bypass the normal die's SuccessAtk event. Ruina
        // calls this with the actual attacking die only when the mass attack hits.
        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnSucceedAreaAttack))]
        private static class Patch_AreaHit
        {
            private static void Prefix(BattleDiceBehavior behavior)
            {
                var card = behavior?.card;
                if (IsRetained(behavior) && card != null && card.currentBehavior == behavior &&
                    combats.TryGetValue(card, out var combat))
                    combat.SequenceOf(behavior).Qualified = true;
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.AddDice))]
        private static class Patch_RangedReuse
        {
            private static void Postfix(BattlePlayingCardDataInUnitModel __instance, BattleDiceBehavior diceBehavior)
            {
                // A melee win against a ranged attack queues a copy instead of setting isBonusAttack.
                var source = __instance.currentBehavior;
                if (!diceBehavior.winAgainstFarAtk || source == diceBehavior || !IsRetained(source) ||
                    source.abilityList != diceBehavior.abilityList || !combats.TryGetValue(__instance, out var combat) ||
                    combat.Sequences.ContainsKey(diceBehavior)) return;
                var sequence = combat.SequenceOf(source);
                sequence.Dice.Add(diceBehavior);
                combat.Sequences.Add(diceBehavior, sequence);
            }
        }

        [HarmonyPatch(typeof(BattleKeepedCardDataInUnitModel), nameof(BattleKeepedCardDataInUnitModel.AddBehaviour))]
        private static class Patch_UnopposedDefense
        {
            private static bool Prefix(BattleDiceBehavior behaviour) =>
                !IsRetained(behaviour) || behaviour.card == null || !combats.TryGetValue(behaviour.card, out _);
        }

        [HarmonyPatch(typeof(StageController), "StartAction")]
        private static class Patch_DefendOneSidedAttack
        {
            private static bool Prefix(StageController __instance, BattlePlayingCardDataInUnitModel card)
            {
                var target = card.target;
                if (target == null || !reserves.TryGetValue(target, out _) ||
                    target.IsBreakLifeZero() || target.IsKnockout()) return true;
                var defense = CreateDefense(target, card.owner);
                if (defense == null) return true;
                target.moveDetail.MoveSlow(false);
                if (card.card.GetSpec().Ranged == CardRange.Far) target.moveDetail.Stop();
                else target.moveDetail.Move(card.owner, 15f);
                __instance.sp(card, defense);
                return false;
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnEndBattle))]
        private static class Patch_ClosingQueue
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel __instance)
            {
                if (combats.TryGetValue(__instance, out var combat))
                    combat.RemainingAtEnd = RemainingRetained(__instance);
            }
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnEndBattle))]
        private static class Patch_EndCombat
        {
            private static void Postfix(BattlePlayingCardDataInUnitModel curCard) => Finish(curCard);
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnWaveStart))]
        private static class Patch_NewWave
        {
            private static void Prefix(BattleUnitModel __instance) => reserves.Remove(__instance);
        }

        [HarmonyPatch(typeof(StageController), "RoundEndPhase_ExpandMap")]
        private static class Patch_EndScene
        {
            private static void Postfix(bool __result)
            {
                // False means the stage is still waiting for an effect. True follows the
                // round-end callbacks, including those of a forcibly ended Scene.
                if (!__result) return;
                reserves = new ConditionalWeakTable<BattleUnitModel, Reserve>();
                foreach (var unit in BattleObjectManager.instance.GetList())
                {
                    var card = unit.currentDiceAction;
                    var keep = unit.cardSlotDetail?.keepCard;
                    DiscardSceneDice(keep);
                    if (card != null && card != keep && combats.TryGetValue(card, out _)) DiscardSceneDice(card);
                }
                combats = new ConditionalWeakTable<BattlePlayingCardDataInUnitModel, Combat>();
            }
        }
    }
}
