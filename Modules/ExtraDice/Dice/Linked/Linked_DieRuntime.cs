using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace BEPKeywordSet
{
    internal static class Linked_DieRuntime
    {
        private sealed class Contribution
        {
            internal readonly Dictionary<DiceCardAbilityBase, DiceCardAbilityBase> Templates =
                new Dictionary<DiceCardAbilityBase, DiceCardAbilityBase>();
            internal readonly List<Effect> Team;

            internal Contribution(List<Effect> team) { Team = team; }

            internal void Publish(DiceCardAbilityBase ability)
            {
                if (ability != null && !Borrowed.Contains(ability))
                    Team.Add(new Effect(this, Linked_AbilityCopy.Copy(ability, Templates, null)));
            }
        }

        private sealed class Effect
        {
            internal readonly Contribution Source;
            internal readonly DiceCardAbilityBase Template;
            internal Effect(Contribution source, DiceCardAbilityBase template) { Source = source; Template = template; }
        }

        private sealed class DieState
        {
            internal readonly Contribution Own;
            internal readonly Dictionary<DiceCardAbilityBase, DiceCardAbilityBase> Copies =
                new Dictionary<DiceCardAbilityBase, DiceCardAbilityBase>();
            internal int NextEffect;

            internal DieState(Contribution own) { Own = own; }
        }

        private static readonly List<Effect> Player = new List<Effect>();
        private static readonly List<Effect> Enemy = new List<Effect>();
        // A melee die reused against ranged dice shares this list with the native copy.
        private static readonly Dictionary<List<DiceCardAbilityBase>, DieState> Dice =
            new Dictionary<List<DiceCardAbilityBase>, DieState>();
        private static readonly HashSet<DiceCardAbilityBase> Borrowed = new HashSet<DiceCardAbilityBase>();

        internal static void Prepare(BattleDiceBehavior die)
        {
            if (!Linked_Die.IsLinked(die?.behaviourInCard) || die.card?.owner == null ||
                die.DiceDestroyed || die.card.isDestroyed || die.abilityList == null) return;

            if (!Dice.TryGetValue(die.abilityList, out var state))
            {
                state = new DieState(new Contribution(die.owner.faction == Faction.Player ? Player : Enemy));
                Dice.Add(die.abilityList, state);
                foreach (var ability in die.abilityList) state.Own.Publish(ability);
            }

            var team = state.Own.Team;
            while (state.NextEffect < team.Count)
            {
                var effect = team[state.NextEffect++];
                if (effect.Source == state.Own) continue;
                var copy = Linked_AbilityCopy.Copy(effect.Template, state.Copies, die);
                Borrowed.Add(copy);
                die.AddAbility(copy);
            }
        }

        internal static void Reset()
        {
            foreach (var list in Dice.Keys) list.RemoveAll(Borrowed.Contains);
            Dice.Clear();
            Borrowed.Clear();
            Player.Clear();
            Enemy.Clear();
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.BeforeRollDice))]
        private static class Patch_BeforeRoll
        {
            private static void Prefix(BattleDiceBehavior __instance)
            {
                var card = __instance.card;
                // All three combat managers assign the rolling unit's log before rolling.
                // This also covers mass-summation defense, where currentBehavior can be null.
                if (card != null && card.owner?.battleCardResultLog?.playingCard == card) Prepare(__instance);
            }
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.AddAbility))]
        private static class Patch_AddedAbility
        {
            private static void Postfix(BattleDiceBehavior __instance, DiceCardAbilityBase ability)
            {
                if (Dice.TryGetValue(__instance.abilityList, out var state)) state.Own.Publish(ability);
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.ResetCardQueueWithoutStandby))]
        private static class Patch_SurvivingAreaDice
        {
            private static void Postfix(BattlePlayingCardDataInUnitModel __instance)
            {
                if (Dice.Count == 0) return;
                var area = Singleton<BattleFarAreaPlayManager>.Instance;
                var log = __instance.owner?.battleCardResultLog;
                if (!area.isRunning || log?.playingCard != __instance ||
                    !area.victims.Exists(v => v.playingCard == __instance)) return;

                // After mass defense Ruina constructs fresh dice for the surviving slots.
                // Let them receive the team's effects again without contributing twice.
                foreach (var fresh in __instance.cardBehaviorQueue)
                {
                    if (!Linked_Die.IsLinked(fresh.behaviourInCard)) continue;
                    var old = log.usedDiceList.Find(die => die.Index == fresh.Index);
                    if (old != null && Dice.TryGetValue(old.abilityList, out var prior))
                        Dice[fresh.abilityList] = new DieState(prior.Own);
                }
            }
        }

        [HarmonyPatch(typeof(StageController), "RoundEndPhase_ExpandMap")]
        private static class Patch_EndScene
        {
            private static void Postfix(bool __result) { if (__result) Reset(); }
        }

        [HarmonyPatch]
        private static class Patch_BattleBoundary
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(StageController), nameof(StageController.StartBattle));
                yield return AccessTools.Method(typeof(StageController), nameof(StageController.EndBattle));
            }

            private static void Prefix() => Reset();
        }
    }
}
