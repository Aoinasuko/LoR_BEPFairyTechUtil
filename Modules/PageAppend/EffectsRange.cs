using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPPageAppend
{
    internal static partial class Effects
    {
        [Flags]
        private enum RangeEvent { None = 0, InstantUse = 1, BattleUse = 2, AreaHit = 4, AreaEnd = 8, HitVictim = 16 }

        private sealed class PageRangeEvents
        {
            internal RangeEvent Events;
        }

        private static readonly ConditionalWeakTable<DiceCardSelfAbilityBase, PageRangeEvents> RangeEvents =
            new ConditionalWeakTable<DiceCardSelfAbilityBase, PageRangeEvents>();

        private static bool IsArea(CardRange range) => range == CardRange.FarArea || range == CardRange.FarAreaEach;

        private static bool Overrides(Type type, Type root, string name, params Type[] parameters)
        {
            var method = type.GetMethod(name, parameters);
            return method != null && method.DeclaringType != root && method.GetBaseDefinition().DeclaringType == root;
        }

        // These vanilla use effects only need the owner, card model and/or chosen target.
        // An instant page has no combat queue, rolled dice, clash or later battle callbacks.
        private static readonly HashSet<string> StandaloneUses = Names(
            "AngelicaPuppet_OldBoy AngelicaPuppet_Zelkova angela_guard angela_heaven costDownAndPowerUp drawAndEnergy " +
            "drawCard drawCard2 endurance2 energy1 energy1paralysis1 energy2 energy3AndDraw1 energy4 energyAndCharge " +
            "energySmoke energySmoke2 galaxychild_waiting help_recharge nextCostDown penetrateup1recoverplayerpoint1 " +
            "pinochioego protection2 protection3 quickness1 quickness2 recoverHp1 rolandDrawUtil selfbleeding1 " +
            "selfbleeding1energy1 shyaoAreaStrength smokeOnly1 smokeSelf1 smokeSelf2 smokeSelf3 smokeSelf4 smokeSelf4draw " +
            "smokeSelf7 smokeSelf8 strength1 strength2 strength3 tomerryReady vibrateAdditionEnergy warpCharge3 " +
            "warpCharge4 warpCharge5 warpCharge6 warpCharge8 yesod_final_helper_rest " +
            "AddBullet1AndDraw AddBullet2 Seven_Engagement chargeEnergy chargeProtection copyMostCost costDown1self " +
            "costdecrease1allcardExhaust deerCard discardAndEnergy discardRandomAndEnergy discard_lowest discardall " +
            "discardlowest1draw dmgUpFriend3 draw1CardAndHighlanderEnergy drawCard3highlander drawCardWarp " +
            "endurance1emotion endurance1friend endurance2friend hanaDiscardDraw indexRelease1 otherAlly2protection2 " +
            "protection1friend punchDraw shyaoSelfBurn sweeperUnique warpOvercharge");

        private static HashSet<string> Names(string value) =>
            new HashSet<string>(value.Split(' '), StringComparer.Ordinal);

        private static bool VanillaName(Type type, Type root, string prefix, HashSet<string> names) =>
            type.Assembly == root.Assembly && type.Name.StartsWith(prefix, StringComparison.Ordinal) &&
            names.Contains(type.Name.Substring(prefix.Length));

        internal static void TrackRange(DiceCardSelfAbilityBase ability, DiceCardXmlInfo source, DiceCardXmlInfo result)
        {
            if (ability == null || source.Spec == null || result.Spec == null) return;
            var from = source.Spec.Ranged;
            var to = result.Spec.Ranged;
            if (from == to) return;
            // Transferred exploration scripts implement both hit callbacks and
            // choose one from the live page's range. Translating an area donor's
            // hit again on a melee or ranged base would apply it twice.
            const string exploration = "BEPFTUExplorePage_";
            if (source.Script?.StartsWith(exploration, StringComparison.Ordinal) == true)
            {
                if (to == CardRange.Instance && source.Script.StartsWith(exploration + "Use_", StringComparison.Ordinal))
                    RangeEvents.GetOrCreateValue(ability).Events = RangeEvent.BattleUse;
                return;
            }
            var type = ability.GetType();
            var root = typeof(DiceCardSelfAbilityBase);
            var events = RangeEvent.None;
            if (from == CardRange.Instance && to != CardRange.Instance &&
                Overrides(type, root, nameof(ability.OnUseInstance), typeof(BattleUnitModel), typeof(BattleDiceCardModel), typeof(BattleUnitModel)) &&
                !Overrides(type, root, nameof(ability.OnUseCard)) &&
                !(ability is DiceCardSelfAbility_oz_emerald) && !(ability is DiceCardSelfAbility_ozma_forgotten))
                events |= RangeEvent.InstantUse;
            if (to == CardRange.Instance && from != CardRange.Instance &&
                VanillaName(type, root, "DiceCardSelfAbility_", StandaloneUses) &&
                !Overrides(type, root, nameof(ability.OnUseInstance), typeof(BattleUnitModel), typeof(BattleDiceCardModel), typeof(BattleUnitModel)))
                events |= RangeEvent.BattleUse;
            if (IsArea(to) && !IsArea(from) &&
                (Overrides(type, root, nameof(ability.OnSucceedAttack)) ||
                 Overrides(type, root, nameof(ability.OnSucceedAttack), typeof(BattleDiceBehavior))))
                events |= RangeEvent.HitVictim;
            if (IsArea(from) && !IsArea(to) && to != CardRange.Instance)
            {
                if (Overrides(type, root, nameof(ability.OnSucceedAreaAttack), typeof(BattleUnitModel)))
                    events |= RangeEvent.AreaHit;
                if (Overrides(type, root, nameof(ability.OnEndAreaAttack)))
                    events |= RangeEvent.AreaEnd;
            }
            if (events != RangeEvent.None)
                RangeEvents.GetOrCreateValue(ability).Events = events;
        }

        internal static bool NeedsRangeAdapter(DiceCardSelfAbilityBase ability) =>
            ability != null && RangeEvents.TryGetValue(ability, out _);

        private static bool HasRangeEvent(DiceCardSelfAbilityBase ability, RangeEvent which) =>
            RangeEvents.TryGetValue(ability, out var value) && (value.Events & which) != 0;

        internal static void UseInBattle(DiceCardSelfAbilityBase ability, BattlePlayingCardDataInUnitModel play)
        {
            if (!HasRangeEvent(ability, RangeEvent.InstantUse) || play?.card == null)
            {
                ability.OnUseCard();
                return;
            }
            try
            {
                if (ability.GetType() == typeof(DiceCardSelfAbility_selfstunwithabil))
                {
                    // Preparation Stance also resets the speed-die selection UI during assignment.
                    // In battle the slot has already been committed.
                    play.owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Stun, 1, play.owner);
                    play.owner.bufListDetail.AddKeywordBufByCard(KeywordBuf.Strength, 3, play.owner);
                    play.owner.allyCardDetail.AddNewCard(616007);
                }
                else ability.OnUseInstance(play.owner, play.card, play.target);
            }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        internal static void UseInstant(DiceCardSelfAbilityBase ability, BattleUnitModel unit,
            BattleDiceCardModel self, BattleUnitModel target, DiceCardSelfAbilityBase wrapper)
        {
            if (!HasRangeEvent(ability, RangeEvent.BattleUse))
            {
                ability.OnUseInstance(unit, self, target);
                return;
            }
            var previous = ability.card;
            ability.card = new BattlePlayingCardDataInUnitModel
            {
                owner = unit, card = self, target = target, earlyTarget = target, cardAbility = wrapper
            };
            try { ability.OnUseCard(); }
            catch (Exception ex) { Debug.LogException(ex); }
            finally { ability.card = previous; }
        }

        // GiveDamage supplies the actual victim to dice but drops it from the native page
        // notification. Keep that one notification scoped, including nested damage callbacks.
        [ThreadStatic] private static BattleDiceBehavior notifyingDie;
        [ThreadStatic] private static BattleUnitModel notifyingVictim;

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GiveDamage))]
        private static class NativePageHit
        {
            [HarmonyPriority(Priority.Last)]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var original = AccessTools.Method(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnSucceedAttack));
                var replacement = AccessTools.Method(typeof(Effects), nameof(NotifyPageHit));
                var result = new List<CodeInstruction>();
                foreach (var ins in instructions)
                {
                    if (ins.Calls(original))
                    {
                        result.Add(new CodeInstruction(OpCodes.Ldarg_1).MoveLabelsFrom(ins).MoveBlocksFrom(ins));
                        ins.opcode = OpCodes.Call;
                        ins.operand = replacement;
                    }
                    result.Add(ins);
                }
                return result;
            }
        }

        private static void NotifyPageHit(BattlePlayingCardDataInUnitModel play, BattleDiceBehavior die, BattleUnitModel victim)
        {
            if (!(play.cardAbility is CombinedPageAbility))
            {
                play.OnSucceedAttack(die);
                return;
            }
            var oldDie = notifyingDie;
            var oldVictim = notifyingVictim;
            notifyingDie = die;
            notifyingVictim = victim;
            try { play.OnSucceedAttack(die); }
            finally { notifyingDie = oldDie; notifyingVictim = oldVictim; }
        }

        private static void WithHitVictim(BattlePlayingCardDataInUnitModel action, BattleUnitModel target, Action callback)
        {
            var previous = action.target;
            int previousSlot = action.targetSlotOrder;
            var slot = action.subTargets?.Find(x => x.target == target);
            action.target = target;
            if (slot != null) action.targetSlotOrder = slot.targetSlotOrder;
            try { callback(); }
            finally { action.target = previous; action.targetSlotOrder = previousSlot; }
        }

        internal static void HitInBattle(DiceCardSelfAbilityBase ability)
        {
            if (HasRangeEvent(ability, RangeEvent.HitVictim) && notifyingVictim != null && notifyingDie?.card == ability.card)
                WithHitVictim(ability.card, notifyingVictim, ability.OnSucceedAttack);
            else ability.OnSucceedAttack();
        }

        internal static void HitInBattle(DiceCardSelfAbilityBase ability, BattleDiceBehavior die)
        {
            var victim = die == notifyingDie ? notifyingVictim : die?.card?.target;
            if (HasRangeEvent(ability, RangeEvent.HitVictim) && victim != null && die?.card == ability.card)
                WithHitVictim(ability.card, victim, () => ability.OnSucceedAttack(die));
            else ability.OnSucceedAttack(die);
            if (HasRangeEvent(ability, RangeEvent.AreaHit) && victim != null && die?.card != null &&
                die.card.card != null && !IsArea(die.card.card.GetSpec().Ranged))
            {
                try { ability.OnSucceedAreaAttack(victim); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }

        internal static void EndInBattle(DiceCardSelfAbilityBase ability)
        {
            // Vanilla's area manager sends area-end immediately before battle-end.
            if (HasRangeEvent(ability, RangeEvent.AreaEnd) && ability.card?.card != null &&
                !IsArea(ability.card.card.GetSpec().Ranged))
            {
                try { ability.OnEndAreaAttack(); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
            ability.OnEndBattle();
        }

        internal static void TrackDieRange(BattleDiceBehavior die, DiceCardAbilityBase ability,
            DiceCardXmlInfo source, DiceCardXmlInfo result)
        {
            if (ability == null || source.Spec == null || result.Spec == null) return;
            bool toArea = IsArea(result.Spec.Ranged);
            if (IsArea(source.Spec.Ranged) == toArea || result.Spec.Ranged == CardRange.Instance) return;
            var root = typeof(DiceCardAbilityBase);
            var type = ability.GetType();
            bool normal = Overrides(type, root, nameof(ability.OnSucceedAttack));
            bool area = Overrides(type, root, nameof(ability.OnSucceedAreaAttack), typeof(BattleUnitModel));
            // The target-taking attack overload is native to both ranges. Only translate the
            // range-specific hook; a script with its own hook for both ranges chooses its own behavior.
            if (toArea ? !normal || area : !area || normal) return;
            die.AddAbility(new DieRangeHit(ability, toArea));
        }

        private sealed class DieRangeHit : DiceCardAbilityBase
        {
            private readonly DiceCardAbilityBase source;
            private readonly bool toArea;

            internal DieRangeHit(DiceCardAbilityBase source, bool toArea)
            {
                this.source = source;
                this.toArea = toArea;
            }
            public override void OnSucceedAttack(BattleUnitModel target)
            {
                if (toArea || target == null || card?.card == null || IsArea(card.card.GetSpec().Ranged)) return;
                try { source.OnSucceedAreaAttack(target); }
                catch (Exception ex) { Debug.LogException(ex); }
            }

            public override void OnSucceedAreaAttack(BattleUnitModel target)
            {
                if (!toArea || target == null || card?.card == null || !IsArea(card.card.GetSpec().Ranged)) return;
                try { WithHitVictim(card, target, source.OnSucceedAttack); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }
    }
}
