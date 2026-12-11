using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BEPPageAppend
{
    // Ruina stores one page ability on the card. Preserve a separate instance of
    // each source script so counters, temporary flags and callbacks follow the native lifecycle.
    internal sealed class CombinedPageAbility : DiceCardSelfAbilityBase
    {
        private readonly DiceCardSelfAbilityBase[] children;

        internal CombinedPageAbility(DiceCardSelfAbilityBase[] children)
        {
            this.children = children;
        }

        private IEnumerable<DiceCardSelfAbilityBase> Active
        {
            get
            {
                foreach (var child in children)
                {
                    if (child == null) continue;
                    child.card = card;
                    yield return child;
                }
            }
        }

        private void Run(Action<DiceCardSelfAbilityBase> callback)
        {
            foreach (var child in Active) callback(child);
        }

        private bool Require(Func<DiceCardSelfAbilityBase, bool> condition)
        {
            // Some selection and draw hooks change state while checking eligibility.
            bool accepted = true;
            foreach (var child in Active) accepted &= condition(child);
            return accepted;
        }

        internal T Resolve<T>(int slot) where T : DiceCardSelfAbilityBase
        {
            if (slot < 0) return Active.OfType<T>().FirstOrDefault();
            var child = slot < children.Length ? children[slot] as T : null;
            if (child != null) child.card = card;
            return child;
        }

        public override string[] Keywords { get { return Active.SelectMany(a => a.Keywords).Distinct().ToArray(); } }
        public override bool IsUniteCard { get { return Active.Any(a => a.IsUniteCard); } }

        public override bool IsTargetChangable(BattleUnitModel attacker)
        {
            return Require(a => a.IsTargetChangable(attacker));
        }

        public override bool IsTrueDamage()
        {
            return Active.Any(a => a.IsTrueDamage());
        }

        public override void OnAddToHand(BattleUnitModel owner)
        {
            Run(a => a.OnAddToHand(owner));
        }

        public override bool OnChooseCard(BattleUnitModel owner)
        {
            return Require(a => a.OnChooseCard(owner));
        }

        public override void OnApplyCard()
        {
            Run(a => a.OnApplyCard());
        }

        public override void OnReleaseCard()
        {
            Run(a => a.OnReleaseCard());
        }

        public override bool BeforeAddToHand(BattleUnitModel unit, BattleDiceCardModel self)
        {
            return Require(a => a.BeforeAddToHand(unit, self));
        }

        public override void OnStartBattle()
        {
            for (int slot = 0; slot < children.Length; slot++)
            {
                var child = children[slot];
                if (child == null) continue;
                child.card = card;
                Effects.StartInBattle(child, slot);
            }
        }

        public override void OnStartBattleAfterCreateBehaviour()
        {
            Run(a => a.OnStartBattleAfterCreateBehaviour());
        }

        public override void OnEndBattle()
        {
            Run(Effects.EndInBattle);
        }

        public override void OnUseCard()
        {
            Run(a => Effects.UseInBattle(a, card));
        }

        public override void OnEnterCardPhase(BattleUnitModel unit, BattleDiceCardModel self)
        {
            Run(a => a.OnEnterCardPhase(unit, self));
        }

        public override void OnStartParrying()
        {
            Run(a => a.OnStartParrying());
        }

        public override void OnStartOneSideAction()
        {
            Run(a => a.OnStartOneSideAction());
        }

        public override void BeforeRollDice(BattleDiceBehavior behavior)
        {
            Run(a => a.BeforeRollDice(behavior));
        }

        public override void BeforeGiveDamage(BattleDiceBehavior behavior)
        {
            Run(a => a.BeforeGiveDamage(behavior));
        }

        public override void AfterGiveDamage(int damage, BattleUnitModel target)
        {
            Run(a => a.AfterGiveDamage(damage, target));
        }

        public override void OnWinParryingAtk()
        {
            Run(a => a.OnWinParryingAtk());
        }

        public override void OnWinParryingDef()
        {
            Run(a => a.OnWinParryingDef());
        }

        public override void OnLoseParrying()
        {
            Run(a => a.OnLoseParrying());
        }

        public override void OnDrawParrying()
        {
            Run(a => a.OnDrawParrying());
        }

        public override void OnSucceedAttack()
        {
            Run(a => Effects.HitInBattle(a));
        }

        public override void OnSucceedAttack(BattleDiceBehavior behavior)
        {
            Run(a => Effects.HitInBattle(a, behavior));
        }

        public override void OnRollDice(BattleDiceBehavior behavior)
        {
            Run(a => a.OnRollDice(behavior));
        }

        public override void OnSucceedAreaAttack(BattleUnitModel target)
        {
            Run(a => a.OnSucceedAreaAttack(target));
        }

        public override void OnRollAreaAttack()
        {
            Run(a => a.OnRollAreaAttack());
        }

        public override void OnEndAreaAttack()
        {
            Run(a => a.OnEndAreaAttack());
        }

        public override void AfterAction()
        {
            Run(a => a.AfterAction());
        }

        public override void OnSucceedDefense()
        {
            Run(a => a.OnSucceedDefense());
        }

        public override void OnDiscard(BattleUnitModel unit, BattleDiceCardModel self)
        {
            Run(a => a.OnDiscard(unit, self));
        }

        public override bool IsFixedCost()
        {
            return Active.Any(a => a.IsFixedCost());
        }

        public override int GetCostLast(BattleUnitModel unit, BattleDiceCardModel self, int oldCost)
        {
            return Active.Aggregate(oldCost, (current, a) => a.GetCostLast(unit, self, current));
        }

        public override int GetCostAdder(BattleUnitModel unit, BattleDiceCardModel self)
        {
            return Active.Sum(a => a.GetCostAdder(unit, self));
        }

        public override void OnUseInstance(BattleUnitModel unit, BattleDiceCardModel self, BattleUnitModel targetUnit)
        {
            Run(a => Effects.UseInstant(a, unit, self, targetUnit, this));
        }

        public override bool IsOnlyAllyUnit()
        {
            return Active.Any(a => a.IsOnlyAllyUnit());
        }

        public override bool IsTargetableSelf()
        {
            return Active.Any(a => a.IsTargetableSelf());
        }

        public override bool IsTargetableAllUnit()
        {
            return Active.Any(a => a.IsTargetableAllUnit());
        }

        public override bool IsValidTarget(BattleUnitModel unit, BattleDiceCardModel self, BattleUnitModel targetUnit)
        {
            return Require(a => a.IsValidTarget(unit, self, targetUnit));
        }

        public override void OnActivateResonance()
        {
            Run(a => a.OnActivateResonance());
        }

        public override void OnRoundEnd(BattleUnitModel unit, BattleDiceCardModel self)
        {
            Run(a => a.OnRoundEnd(unit, self));
        }

        public override void OnUseOtherCard_inHand(BattleUnitModel unit, BattleDiceCardModel self, BattlePlayingCardDataInUnitModel curCard)
        {
            Run(a => a.OnUseOtherCard_inHand(unit, self, curCard));
        }

        public override void OnLoseParrying_inHand(BattleUnitModel unit, BattleDiceCardModel self, BattleDiceBehavior behavior)
        {
            Run(a => a.OnLoseParrying_inHand(unit, self, behavior));
        }

        public override void OnWinParrying_inHand(BattleUnitModel unit, BattleDiceCardModel self, BattleDiceBehavior behavior)
        {
            Run(a => a.OnWinParrying_inHand(unit, self, behavior));
        }

        public override void OnRoundEnd_inHand(BattleUnitModel unit, BattleDiceCardModel self)
        {
            Run(a => a.OnRoundEnd_inHand(unit, self));
        }

        public override void OnRoundStart_inHand(BattleUnitModel unit, BattleDiceCardModel self)
        {
            Run(a => a.OnRoundStart_inHand(unit, self));
        }

        public override void OnBreakState_inHand(BattleUnitModel unit, BattleDiceCardModel self)
        {
            Run(a => a.OnBreakState_inHand(unit, self));
        }

        public override void OnSucceedAtkEvent()
        {
            Run(a => a.OnSucceedAtkEvent());
        }

        public override void OnSucceedDefEvent()
        {
            Run(a => a.OnSucceedDefEvent());
        }

        public override void OnUseCardEvent()
        {
            Run(a => a.OnUseCardEvent());
        }
    }

    // These native dice and animation scripts look up a particular page script to
    // exchange battle state (e.g. Rip Space's charge). Keep their typed lookups working.
    [HarmonyPatch]
    internal static class NativePageAbilityLookups
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(BehaviourAction_warpSkill), "GetMovingAction");
            yield return AccessTools.DeclaredMethod(typeof(BehaviourAction_vibrateAddition), "GetMovingAction");
            yield return AccessTools.DeclaredMethod(typeof(DiceCardAbility_warpSkillDice), "BeforeRollDice");
            yield return AccessTools.DeclaredMethod(typeof(DiceCardAbility_argaliaDistortedDice1), "OnSucceedAttack", new[] { typeof(BattleUnitModel) });
            yield return AccessTools.DeclaredMethod(typeof(DiceCardAbility_argaliaDistortedDice2), "BeforeGiveDamage", new[] { typeof(BattleUnitModel) });
            yield return AccessTools.DeclaredMethod(typeof(DiceCardAbility_wolfEgoDice1), "OnSucceedAttack", Type.EmptyTypes);
            yield return AccessTools.DeclaredMethod(typeof(DiceCardAbility_wolfEgoDice1), "OnWinParrying");
            yield return AccessTools.DeclaredMethod(typeof(DiceCardAbility_wolfEgoDice2), "OnSucceedAttack", new[] { typeof(BattleUnitModel) });
        }

        [HarmonyPriority(Priority.Last)]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            bool animation = typeof(BehaviourActionBase).IsAssignableFrom(original.DeclaringType);
            var resolve = AccessTools.DeclaredMethod(typeof(Effects),
                animation ? nameof(Effects.ResolveAnimationState) : nameof(Effects.ResolveDieState));
            var result = new List<CodeInstruction>();
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Isinst && instruction.operand is Type type &&
                    type.IsSubclassOf(typeof(DiceCardSelfAbilityBase)))
                {
                    var context = new CodeInstruction(animation ? OpCodes.Ldarg_1 : OpCodes.Ldarg_0);
                    context.labels.AddRange(instruction.labels);
                    instruction.labels.Clear();
                    context.blocks.AddRange(instruction.blocks);
                    instruction.blocks.Clear();
                    result.Add(context);
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = resolve.MakeGenericMethod(type);
                }
                result.Add(instruction);
            }
            return result;
        }
    }
}
