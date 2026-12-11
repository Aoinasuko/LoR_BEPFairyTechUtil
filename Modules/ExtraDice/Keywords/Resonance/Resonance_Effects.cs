using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class Resonance_Effects
    {
        [ThreadStatic] internal static Resonance_Context Current;
        [ThreadStatic] private static BattleDiceBehavior damaging;

        private static BattleUnitModel Opponent(BattleDiceBehavior die) => die?.TargetDice?.card?.owner ?? die?.card?.target;

        private static Resonance_Context ForDie(Resonance_Timing timing, BattleDiceBehavior die, BattleUnitModel target)
        {
            int count;
            bool active = timing == Resonance_Timing.OnRoll
                ? DiceUtilities.TryGetResonanceAtRoll(die, out count)
                : DiceUtilities.TryGetResonanceAtEvent(die, out count);
            return active ? new Resonance_Context(timing, die.card, die, target, count) : null;
        }

        private static void Call(IResonanceListener listener, Resonance_Context context)
        {
            try { listener.OnResonanceEvent(context); }
            catch (Exception error) { Debug.LogException(error); }
        }

        private static void NotifyDie(Resonance_Context context)
        {
            var abilities = context.Die.abilityList;
            if (abilities == null || !abilities.Exists(x => x is IResonanceListener)) return;
            foreach (var ability in abilities.ToArray())
                if (ability is IResonanceListener listener && abilities.Contains(ability)) Call(listener, context);
        }

        private static void Notify(Resonance_Context context)
        {
            if (context == null) return;
            if (context.Page.cardAbility is IResonanceListener listener) Call(listener, context);
            if (context.Die != null) NotifyDie(context);
            Resonance_Passives.Notify(context);
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnUseCard))]
        private static class Patch_Use
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel __instance, out Resonance_Context __state)
            {
                __state = Current;
                var page = __instance;
                Current = null;
                if (!DiceUtilities.TryGetResonanceOnUse(page, out int count)) return;
                var context = new Resonance_Context(Resonance_Timing.OnUse, page, null, page.target, count);
                var dice = page.GetDiceBehaviorList();
                Current = context;
                Notify(context);
                // DiceCardAbilityBase has no native OnUseCard. Only the coin abilities
                // present on this play receive the equivalent listener callback.
                HashSet<BattleDiceBehavior> notified = null;
                foreach (var die in dice)
                {
                    if (die.DiceDestroyed || !Coin_Die.IsCoin(die.behaviourInCard) ||
                        !die.abilityList.Exists(x => x is IResonanceListener)) continue;
                    if (notified == null) notified = new HashSet<BattleDiceBehavior>();
                    if (!notified.Add(die)) continue;
                    Current = new Resonance_Context(context.Timing, page, die, context.Target, count);
                    NotifyDie(Current);
                }
                Current = context;
            }

            private static void Finalizer(Resonance_Context __state) => Current = __state;
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnRollDice))]
        private static class Patch_Roll
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel __instance, BattleDiceBehavior behavior, out Resonance_Context __state)
            {
                __state = Current;
                Current = behavior?.card == __instance ? ForDie(Resonance_Timing.OnRoll, behavior, Opponent(behavior)) : null;
                Notify(Current);
            }

            private static void Finalizer(Resonance_Context __state) => Current = __state;
        }

        [HarmonyPatch]
        private static class Patch_PageClash
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnWinParryingAttack));
                yield return AccessTools.Method(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnWinParryingDefense));
                yield return AccessTools.Method(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnLoseParrying));
            }

            private static void Prefix(BattlePlayingCardDataInUnitModel __instance, MethodBase __originalMethod, out Resonance_Context __state)
            {
                __state = Current;
                var die = __instance.currentBehavior;
                var timing = __originalMethod.Name == nameof(BattlePlayingCardDataInUnitModel.OnLoseParrying)
                    ? Resonance_Timing.OnClashLose : Resonance_Timing.OnClashWin;
                Current = die?.card == __instance ? ForDie(timing, die, Opponent(die)) : null;
                Notify(Current);
            }

            private static void Finalizer(Resonance_Context __state) => Current = __state;
        }

        // Native GiveDamage enters its successful-hit callbacks only after blocking,
        // damage and target checks. Hold that context across the die and page callbacks,
        // including all the separate callbacks Ruina emits for a successful area hit.
        private struct DamageScope
        {
            internal BattleDiceBehavior PreviousDie;
            internal Resonance_Context PreviousContext;
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GiveDamage))]
        private static class Patch_Damage
        {
            private static void Prefix(BattleDiceBehavior __instance, out DamageScope __state)
            {
                __state = new DamageScope { PreviousDie = damaging, PreviousContext = Current };
                damaging = __instance;
                Current = null;
            }

            private static void Finalizer(DamageScope __state)
            {
                damaging = __state.PreviousDie;
                Current = __state.PreviousContext;
            }
        }

        private static void EnterHit(BattleDiceBehavior die, BattleUnitModel target, ref Resonance_Context restore)
        {
            if (Current?.Timing != Resonance_Timing.OnHit || Current.Die != die || Current.Target != target)
            {
                Current = ForDie(Resonance_Timing.OnHit, die, target);
                Notify(Current);
            }
            if (damaging != null && die == damaging) restore = Current;
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnSucceedAreaAttack))]
        private static class Patch_AreaPage
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel __instance, BattleUnitModel target, out Resonance_Context __state)
            {
                __state = Current;
                EnterHit(damaging?.card == __instance ? damaging : __instance.currentBehavior, target, ref __state);
            }

            private static void Finalizer(Resonance_Context __state) => Current = __state;
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnSucceedAreaAttack))]
        private static class Patch_AreaHit
        {
            private static void Prefix(BattleUnitModel __instance, BattleDiceBehavior behavior, BattleUnitModel target, out Resonance_Context __state)
            {
                __state = Current;
                if (behavior?.card?.owner == __instance) EnterHit(behavior, target, ref __state);
                else Current = null;
            }

            private static void Finalizer(Resonance_Context __state) => Current = __state;
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnSucceedAttack))]
        private static class Patch_EndHit
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel __instance, BattleDiceBehavior behavior, out Resonance_Context __state)
            {
                __state = Current;
                if (Current?.Timing != Resonance_Timing.OnHit || Current.Page != __instance || Current.Die != behavior)
                    Current = null;
            }

            private static void Finalizer(BattleDiceBehavior behavior, Resonance_Context __state) =>
                Current = damaging == behavior && __state?.Die == behavior ? null : __state;
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.OnEventDiceAbility))]
        private static class Patch_Die
        {
            private static void Prefix(BattleDiceBehavior __instance, DiceCardAbilityBase.DiceCardPassiveType dicePassiveType,
                BattleUnitModel target, out Resonance_Context __state)
            {
                __state = Current;
                Resonance_Timing timing;
                switch (dicePassiveType)
                {
                    case DiceCardAbilityBase.DiceCardPassiveType.RollDice:
                        // Ruina issues this after the page's OnRollDice has returned.
                        Current = ForDie(Resonance_Timing.OnRoll, __instance, Opponent(__instance));
                        return;
                    case DiceCardAbilityBase.DiceCardPassiveType.WinParryingAtk:
                    case DiceCardAbilityBase.DiceCardPassiveType.WinParryingDfn:
                        timing = Resonance_Timing.OnClashWin;
                        break;
                    case DiceCardAbilityBase.DiceCardPassiveType.LoseParrying:
                        timing = Resonance_Timing.OnClashLose;
                        break;
                    case DiceCardAbilityBase.DiceCardPassiveType.SuccessAtk:
                        EnterHit(__instance, target, ref __state);
                        return;
                    default:
                        Current = null;
                        return;
                }
                if (Current?.Timing == timing && Current.Die == __instance) return;
                Current = ForDie(timing, __instance, Opponent(__instance));
                Notify(Current);
            }

            private static void Finalizer(Resonance_Context __state) => Current = __state;
        }
    }
}
