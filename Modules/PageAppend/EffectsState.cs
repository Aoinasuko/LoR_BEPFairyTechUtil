using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    internal static partial class Effects
    {
        private static readonly ConditionalWeakTable<DiceCardXmlInfo, bool[]> ConsumedAbilities =
            new ConditionalWeakTable<DiceCardXmlInfo, bool[]>();
        private static readonly ConditionalWeakTable<DiceCardAbilityBase, SourceDie> DieAbilitySources =
            new ConditionalWeakTable<DiceCardAbilityBase, SourceDie>();
        private static readonly ConditionalWeakTable<DiceCardSelfAbilityBase, PagePart> SinglePageSources =
            new ConditionalWeakTable<DiceCardSelfAbilityBase, PagePart>();
        private static readonly ConditionalWeakTable<BattleDiceBehavior, BattlePlayingCardDataInUnitModel> CounterSources =
            new ConditionalWeakTable<BattleDiceBehavior, BattlePlayingCardDataInUnitModel>();

        private static void CopyConsumedAbilities(DiceCardXmlInfo from, DiceCardXmlInfo to)
        {
            if (ConsumedAbilities.TryGetValue(from, out var slots))
                ConsumedAbilities.Add(to, (bool[])slots.Clone());
        }

        private static bool IsConsumed(DiceCardXmlInfo xml, int slot)
        {
            return ConsumedAbilities.TryGetValue(xml, out var slots) && slots[slot];
        }

        private static int FirstLiveScript(DiceCardXmlInfo xml, DiceCardXmlInfo[] sources)
        {
            for (int i = 0; i < sources.Length; i++)
                if (!string.IsNullOrEmpty(sources[i].Script) && !IsConsumed(xml, i)) return i;
            return -1;
        }

        internal static void StartInBattle(DiceCardSelfAbilityBase child, int slot)
        {
            if (!(child is DiceCardSelfAbility_bremenCard))
            {
                child.OnStartBattle();
                return;
            }

            var xml = child.card.card.XmlData;
            if (!Pages.TryGetValue(xml, out var sources))
            {
                child.OnStartBattle();
                return;
            }
            if (IsConsumed(xml, slot)) return;
            string previous = xml.Script;
            int primary = FirstLiveScript(xml, sources);
            child.OnStartBattle();
            // Chorus clears its live XML script after granting Strength. Spend only this
            // occurrence, preserving a second Chorus and any other ability on the page.
            if (!string.IsNullOrEmpty(xml.Script)) return;
            ConsumedAbilities.GetValue(xml, _ => new bool[sources.Length])[slot] = true;
            int next = FirstLiveScript(xml, sources);
            xml.Script = primary >= 0 && previous == sources[primary].Script ?
                (next >= 0 ? sources[next].Script : "") : previous;
        }

        internal static T ResolveDieState<T>(object ability, DiceCardAbilityBase die) where T : DiceCardSelfAbilityBase
        {
            DieAbilitySources.TryGetValue(die, out var source);
            return ResolveState<T>(ability, die.behavior, die.card, source);
        }

        internal static T ResolveAnimationState<T>(object ability, ref RencounterManager.ActionAfterBehaviour action)
            where T : DiceCardSelfAbilityBase
        {
            var result = action.behaviourResultData;
            var xml = result?.behaviour?.behaviourInCard ?? result?.behaviourRawData;
            // A die has one motion, owned by the base die even when another ability was appended.
            var source = xml != null && Dice.TryGetValue(xml, out var parts) ? parts[0] : null;
            return ResolveState<T>(ability, result?.behaviour, result?.playingCard, source);
        }

        private static T ResolveState<T>(object ability, BattleDiceBehavior die, BattlePlayingCardDataInUnitModel action,
            SourceDie source) where T : DiceCardSelfAbilityBase
        {
            if (action != null && action.isKeepedCard && die != null && CounterSources.TryGetValue(die, out var original))
            {
                action = original;
                ability = original.cardAbility;
            }
            if (ability is CombinedPageAbility combined)
            {
                if (source == null) return combined.Resolve<T>(-1);
                var xml = action?.card?.XmlData;
                if (xml == null || !Pages.TryGetValue(xml, out var pages) || source.PageSlot >= pages.Length ||
                    pages[source.PageSlot] != source.Page) return null;
                return combined.Resolve<T>(source.PageSlot);
            }
            var child = ability as T;
            if (child != null && source != null && SinglePageSources.TryGetValue(child, out var part) &&
                (part.PageSlot != source.PageSlot || part.Page != source.Page)) return null;
            return child;
        }

        private static void RememberCounter(BattleDiceBehavior die)
        {
            var action = die?.card;
            if (action?.card == null || action.isKeepedCard || !Pages.TryGetValue(action.card.XmlData, out _)) return;
            CounterSources.Remove(die);
            CounterSources.Add(die, action);
        }

        // The native counter queue takes dice from several pages and changes their card
        // pointer to the same action. Capture each die's original action before insertion.
        [HarmonyPatch]
        private static class KeepSingleDie
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattleKeepedCardDataInUnitModel), "AddBehaviour");
                yield return AccessTools.DeclaredMethod(typeof(BattleKeepedCardDataInUnitModel), "AddBehaviourForOnlyDefense");
            }

            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleDiceBehavior behaviour) => RememberCounter(behaviour);
        }

        [HarmonyPatch]
        private static class KeepDiceList
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattleKeepedCardDataInUnitModel), "AddBehaviours",
                    new[] { typeof(BattleDiceCardModel), typeof(List<BattleDiceBehavior>) });
                yield return AccessTools.DeclaredMethod(typeof(BattleKeepedCardDataInUnitModel), "AddBehaviours",
                    new[] { typeof(DiceCardXmlInfo), typeof(List<BattleDiceBehavior>) });
            }

            [HarmonyPriority(Priority.Last)]
            private static void Prefix(List<BattleDiceBehavior> behaviourList)
            {
                foreach (var die in behaviourList) RememberCounter(die);
            }
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.CopyAbilityAndStat))]
        private static class CopyCounterSource
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleDiceBehavior __instance, BattleDiceBehavior behavior)
            {
                if (ReferenceEquals(__instance, behavior)) return;
                CounterSources.Remove(__instance);
                if (CounterSources.TryGetValue(behavior, out var action))
                    CounterSources.Add(__instance, action);
            }
        }
    }
}
