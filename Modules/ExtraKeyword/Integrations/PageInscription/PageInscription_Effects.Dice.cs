using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static partial class PageInscription_Effects
    {
        private static ConditionalWeakTable<DiceCardXmlInfo, DiceCardXmlInfo[]> pages;
        private static ConditionalWeakTable<BattleDiceBehavior, BattlePlayingCardDataInUnitModel> counterActions;
        private static Func<DiceCardAbilityBase, object> dieSource;
        private static Func<DiceBehaviour, object> motionSources;
        private static Func<DiceCardSelfAbilityBase, object> singleSource;
        private static FieldInfo sourcePage, sourceSlot;
        private static MethodInfo stockDieResolver, stockMotionResolver;

        // Dice with an absent parent can still exchange state across hits of the same
        // action. Each source slot has its own instance, including two copies of one page.
        private static readonly ConditionalWeakTable<BattlePlayingCardDataInUnitModel,
            Dictionary<KeyValuePair<int, DiceCardXmlInfo>, DiceCardSelfAbilityBase>> DetachedParents =
            new ConditionalWeakTable<BattlePlayingCardDataInUnitModel,
                Dictionary<KeyValuePair<int, DiceCardXmlInfo>, DiceCardSelfAbilityBase>>();

        private static void InstallDieParents(Harmony harmony, Assembly pageAppend, Type effects)
        {
            pages = (ConditionalWeakTable<DiceCardXmlInfo, DiceCardXmlInfo[]>)
                AccessTools.DeclaredField(effects, "Pages").GetValue(null);
            counterActions = (ConditionalWeakTable<BattleDiceBehavior, BattlePlayingCardDataInUnitModel>)
                AccessTools.DeclaredField(effects, "CounterSources").GetValue(null);
            dieSource = ReadSources<DiceCardAbilityBase>(effects, "DieAbilitySources");
            motionSources = ReadSources<DiceBehaviour>(effects, "Dice");
            singleSource = ReadSources<DiceCardSelfAbilityBase>(effects, "SinglePageSources");
            var part = pageAppend.GetInscriptionType("Effects+PagePart");
            sourcePage = AccessTools.DeclaredField(part, "Page");
            sourceSlot = AccessTools.DeclaredField(part, "PageSlot");
            stockDieResolver = AccessTools.DeclaredMethod(effects, "ResolveDieState");
            stockMotionResolver = AccessTools.DeclaredMethod(effects, "ResolveAnimationState");

            // Work at the concrete native call sites. Mono shares the generic resolver's
            // compiled body among reference types, so independently patching its closed
            // instantiations would mix the requested Rip Space, Wolf and Argalia types.
            var native = pageAppend.GetInscriptionType("NativePageAbilityLookups");
            var targets = (IEnumerable<MethodBase>)AccessTools.DeclaredMethod(native, "TargetMethods").Invoke(null, null);
            var afterHost = Hook(nameof(AddParentFallback));
            afterHost.after = new[] { "bep.fairytechutil.pageappend" };
            foreach (var method in targets) harmony.Patch(method, transpiler: afterHost);
        }

        // The host keeps its source metadata in weak tables whose value types are private.
        // Close a typed reader once at startup to call TryGetValue directly on those tables.
        private static Func<TKey, object> ReadSources<TKey>(Type effects, string name) where TKey : class
        {
            var field = AccessTools.DeclaredField(effects, name);
            var read = AccessTools.DeclaredMethod(typeof(PageInscription_Effects), nameof(BindTable))
                .MakeGenericMethod(typeof(TKey), field.FieldType.GetGenericArguments()[1]);
            return (Func<TKey, object>)read.Invoke(null, new[] { field.GetValue(null) });
        }

        private static Func<TKey, object> BindTable<TKey, TValue>(object value)
            where TKey : class where TValue : class
        {
            var table = (ConditionalWeakTable<TKey, TValue>)value;
            return key => key != null && table.TryGetValue(key, out var result) ? result : null;
        }

        private static IEnumerable<CodeInstruction> AddParentFallback(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.opcode != OpCodes.Call || !(instruction.operand is MethodInfo call)
                    || !call.IsGenericMethod) continue;
                var definition = call.GetGenericMethodDefinition();
                bool motion = definition == stockMotionResolver;
                if (!motion && definition != stockDieResolver) continue;
                string fallback = motion ? nameof(RecoverMotionState) : nameof(RecoverDieState);
                yield return new CodeInstruction(motion ? OpCodes.Ldarg_1 : OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(PageInscription_Effects), fallback)
                    .MakeGenericMethod(call.GetGenericArguments()));
            }
        }

        internal static T RecoverDieState<T>(T original, DiceCardAbilityBase die) where T : DiceCardSelfAbilityBase
        {
            if (original != null || die == null) return original;
            var action = GeneratedAction(die.card, die.behavior);
            return action == null ? null : Recover<T>(action, dieSource(die));
        }

        private static T RecoverMotionState<T>(T original, ref RencounterManager.ActionAfterBehaviour motion)
            where T : DiceCardSelfAbilityBase
        {
            if (original != null) return original;
            var result = motion.behaviourResultData;
            var action = GeneratedAction(result?.playingCard, result?.behaviour);
            if (action == null) return null;
            var die = result.behaviour?.behaviourInCard ?? result.behaviourRawData;
            var sources = motionSources(die) as object[];
            return sources == null || sources.Length == 0 ? null : Recover<T>(action, sources[0]);
        }

        private static BattlePlayingCardDataInUnitModel GeneratedAction(BattlePlayingCardDataInUnitModel action,
            BattleDiceBehavior die)
        {
            if (action != null && action.isKeepedCard && die != null && counterActions.TryGetValue(die, out var owner))
                action = owner;
            return action?.card != null && Page_Keywords.IsGenerated(action.card.GetID()) ? action : null;
        }

        private static T Recover<T>(BattlePlayingCardDataInUnitModel action, object source) where T : DiceCardSelfAbilityBase
        {
            if (source == null || !pages.TryGetValue(action.card.XmlData, out var active)) return null;
            var donor = (DiceCardXmlInfo)sourcePage.GetValue(source);
            int slot = (int)sourceSlot.GetValue(source);
            if (slot < 0 || donor == null || (slot < active.Length && ReferenceEquals(active[slot], donor))) return null;

            // A different material face may implement the same native parent class. Use
            // its live charge/flags, but never borrow the base page's unrelated instance.
            T parent = null;
            if (action.cardAbility != null && Children.TryGetValue(action.cardAbility, out var children))
                parent = slot < children.Length ? children[slot] as T : null;
            else if (action.cardAbility is T single && singleSource(single) is object part
                && (int)sourceSlot.GetValue(part) == slot) parent = single;
            if (parent == null)
            {
                var detached = DetachedParents.GetOrCreateValue(action);
                var key = new KeyValuePair<int, DiceCardXmlInfo>(slot, donor);
                if (!detached.TryGetValue(key, out var instance))
                {
                    instance = string.IsNullOrEmpty(donor.Script) ? null :
                        Singleton<AssemblyManager>.Instance.CreateInstance_DiceCardSelfAbility(donor.Script);
                    detached.Add(key, instance);
                }
                parent = instance as T;
            }
            if (parent != null) parent.card = action;
            return parent;
        }
    }
}
