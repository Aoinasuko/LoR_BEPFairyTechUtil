using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Coin_PageOverrides
    {
        private sealed class Conversion
        {
            internal int Power;
            internal bool Resonance;
            internal DiceBehaviour PreviewSource, Preview;

            internal DiceBehaviour Convert(DiceBehaviour die)
            {
                if (die == null || Coin_Die.TryGet(die, out int amount) && amount == Power &&
                    Coin_Die.IsResonance(die) == Resonance) return die;
                var copy = die.Copy();
                Coin_Die.SetDefinition(copy, Power, Resonance);
                return copy;
            }

            internal bool Apply(BattleDiceBehavior die)
            {
                if (die == null) return false;
                var definition = Convert(die.behaviourInCard);
                if (definition == die.behaviourInCard) return false;
                die.behaviourInCard = definition;
                return true;
            }
        }

        private sealed class Play
        {
            internal BattlePlayingCardDataInUnitModel Page;
            internal long Scene;
            internal bool Rolled;
        }

        private sealed class State
        {
            internal int? Base;
            internal Dictionary<int, Conversion> Coins;
            internal List<BattleDiceBehavior> Printed;
            internal List<BattleDiceBehavior> Counters;
            internal Play Current;
        }

        private static readonly ConditionalWeakTable<BattlePlayingCardDataInUnitModel, State> Pages =
            new ConditionalWeakTable<BattlePlayingCardDataInUnitModel, State>();
        private static readonly ConditionalWeakTable<BattleDiceBehavior, Play> CounterOrigins =
            new ConditionalWeakTable<BattleDiceBehavior, Play>();

        internal static BattlePlayingCardDataInUnitModel SourcePage(BattleDiceBehavior die) =>
            die != null && CounterOrigins.TryGetValue(die, out var source) ? source.Page : die?.card;

        internal static void ClearConversions(BattlePlayingCardDataInUnitModel page, int index, List<BattleDiceBehavior> live)
        {
            if (!Pages.TryGetValue(page, out var state)) return;
            if (index == -1) state.Coins?.Clear();
            else state.Coins?.Remove(index);
            if (state.Counters != null)
                foreach (var counter in state.Counters)
                    if (!live.Contains(counter)) live.Add(counter);
        }

        internal static bool TryConvert(BattlePlayingCardDataInUnitModel page, int index, int power, bool resonance)
        {
            var printed = page?.card?.GetBehaviourList();
            if (page == null || page.isDestroyed || printed == null || index < 0 || index >= printed.Count ||
                printed[index] == null || Void_Die.IsVoid(printed[index]))
                return false;
            var state = Pages.GetOrCreateValue(page);
            if (state.Coins == null) state.Coins = new Dictionary<int, Conversion>();
            bool changed = !state.Coins.TryGetValue(index, out var rule) || rule.Power != power || rule.Resonance != resonance;
            if (changed) state.Coins[index] = rule = new Conversion { Power = power, Resonance = resonance };
            var original = state.Printed?.Find(d => d.Index == index);
            var current = page.GetDiceBehaviorList();
            var die = original != null && current.Contains(original) ? original : current.Find(d => d.Index == index);
            changed |= rule.Apply(die);
            // A counter may already be in its owner's separate keep queue.
            var counter = state.Counters?.Find(d => d.Index == index);
            if (counter != die) changed |= rule.Apply(counter);
            if (changed) DieChange_Presentation.Play(page, index, new List<DiceBehaviour>(printed)
            {
                [index] = EffectiveDie(page, index, printed[index])
            });
            return true;
        }

        internal static DiceBehaviour EffectiveDie(BattlePlayingCardDataInUnitModel page, int diceIndex, DiceBehaviour fallback)
        {
            if (fallback == null || page == null || !Pages.TryGetValue(page, out var state) ||
                state.Coins == null || !state.Coins.TryGetValue(diceIndex, out var rule)) return fallback;
            if (rule.PreviewSource != fallback)
            {
                rule.PreviewSource = fallback;
                rule.Preview = rule.Convert(fallback);
            }
            return rule.Preview;
        }

        internal static void SetBasePower(BattlePlayingCardDataInUnitModel page, int power)
        {
            if (page == null || page.isDestroyed) return;
            var state = Pages.GetOrCreateValue(page);
            if (state.Base == power) return;
            state.Base = power;
            Coin_ActionPreview.Refresh(page);
        }

        internal static bool TryGetBasePower(BattlePlayingCardDataInUnitModel page, out int power)
        {
            power = 0;
            if (page == null) return false;
            if (Pages.TryGetValue(page, out var state) && state.Base.HasValue)
            {
                power = state.Base.Value;
                return true;
            }
            // The shared keep queue's display card is just its first source.
            return !page.isKeepedCard && page.card != null && DieDefinitions.TryGetBasePower(page.card.GetID(), out power);
        }

        private static Play GetPlay(BattlePlayingCardDataInUnitModel page, State state)
        {
            if (state.Current == null || state.Current.Scene != Coin_Scene.SceneId)
                state.Current = new Play { Page = page, Scene = Coin_Scene.SceneId };
            return state.Current;
        }

        internal static bool TryStartCoin(BattleDiceBehavior die, bool firstPreviewCoin, out int basis)
        {
            var page = die.card;
            basis = 0;
            Play source = null;
            if (page.isKeepedCard) CounterOrigins.TryGetValue(die, out source);
            if (!Coin_Scene.IsLiveDie(die))
                return firstPreviewCoin && TryGetBasePower(source?.Page ?? page, out basis);
            var play = source ?? GetPlay(page, Pages.GetOrCreateValue(page));
            if (play.Rolled) return false;
            play.Rolled = true;
            return TryGetBasePower(play.Page, out basis);
        }

        internal static void EndPlay(BattlePlayingCardDataInUnitModel page)
        {
            if (page != null && Pages.TryGetValue(page, out var state)) state.Current = null;
        }

        // Capture the actual native dice before the game splits off Standby or removes
        // destroyed indices. The card model (and any other play using it) is never edited.
        private static List<BattleDiceBehavior> Bind(List<BattleDiceBehavior> dice, BattlePlayingCardDataInUnitModel page, bool standby)
        {
            if (!Pages.TryGetValue(page, out var state))
            {
                if (!standby || !dice.Exists(d => d.Type == BehaviourType.Standby)) return dice;
                state = Pages.GetOrCreateValue(page);
            }
            // OnStandbyBehaviour removes the counter dice from this temporary list.
            state.Printed = standby ? new List<BattleDiceBehavior>(dice) : dice;
            if (standby) state.Counters = null;
            foreach (var die in dice)
            {
                if (state.Coins != null && state.Coins.TryGetValue(die.Index, out var rule))
                    rule.Apply(die);
                if (standby && die.Type == BehaviourType.Standby)
                {
                    if (state.Counters == null) state.Counters = new List<BattleDiceBehavior>();
                    state.Counters.Add(die);
                    CounterOrigins.Add(die, GetPlay(page, state));
                }
            }
            return dice;
        }

        [HarmonyPatch]
        private static class Patch_Build
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.ResetCardQueue));
                yield return AccessTools.Method(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.ResetCardQueueWithoutStandby));
                yield return AccessTools.Method(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnStandbyBehaviour));
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
            {
                var factory = AccessTools.Method(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.CreateDiceCardBehaviorList));
                var bind = AccessTools.Method(typeof(Coin_PageOverrides), nameof(Bind));
                bool standby = original.Name == nameof(BattlePlayingCardDataInUnitModel.OnStandbyBehaviour);
                foreach (var instruction in instructions)
                {
                    yield return instruction;
                    if (!instruction.Calls(factory)) continue;
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(standby ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0);
                    yield return new CodeInstruction(OpCodes.Call, bind);
                }
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.CopyDiceBehaviour))]
        private static class Patch_CopyCounter
        {
            private static void Postfix(BattleDiceBehavior battleDiceBehavior, BattleDiceBehavior __result)
            {
                if (CounterOrigins.TryGetValue(battleDiceBehavior, out var source))
                    CounterOrigins.Add(__result, source);
            }
        }
    }
}
