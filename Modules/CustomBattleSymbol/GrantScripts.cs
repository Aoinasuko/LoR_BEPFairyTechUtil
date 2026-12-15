using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace BEPFTU.CustomBattleSymbol
{
    /// <summary>Optional base for a grantscript. The inherited id identifies its symbol.</summary>
    public abstract class BattleSymbolGrantScript : PassiveAbilityBase
    {
        /// <summary>Reserve this symbol for the current librarian's reception results.</summary>
        protected bool TryQueueReward(bool requireVictory = false) =>
            BattleSymbols.TryQueueReward(owner, id, requireVictory);
    }

    // Keep checks separate from PassiveList. This also puts newly added passives
    // before the checks, without exposing unearned effects or modifying combat stats.
    internal sealed class GrantScripts
    {
        private sealed class Listener
        {
            internal SymbolDefinition Symbol;
            internal Type Type;
        }

        private sealed class Instance
        {
            internal PassiveAbilityBase Script;
            internal bool Running, Failed;
        }

        private static readonly Dictionary<MethodBase, List<(Listener Listener, MethodInfo Callback, bool HasArgs)>> Events =
            new Dictionary<MethodBase, List<(Listener, MethodInfo, bool)>>();
        private readonly Dictionary<Listener, Instance> instances = new Dictionary<Listener, Instance>();
        private readonly ReceptionRewards rewards;
        private readonly UnitBattleDataModel unit;

        internal GrantScripts(ReceptionRewards rewards, UnitBattleDataModel unit)
        {
            this.rewards = rewards;
            this.unit = unit;
        }

        // Only intercept events that an active provider actually overrides.
        internal static void Install(Harmony harmony, IEnumerable<SymbolDefinition> symbols)
        {
            foreach (var symbol in symbols)
            {
                foreach (var type in symbol.GrantScripts)
                {
                    // A provider can reference an unavailable assembly in a method signature.
                    // Keep the other providers and the symbol inventory usable.
                    try { Subscribe(new Listener { Symbol = symbol, Type = type }); }
                    catch (Exception error) { Catalog.Warn("grantscript " + type.FullName, error); }
                }
            }
            foreach (var target in Events.Keys)
            {
                var handler = nameof(AfterEvent);
                HarmonyMethod prefix = null;
                switch (target.Name)
                {
                    case nameof(BattleUnitPassiveDetail.ChangeDiceResult): handler = nameof(AfterDice); break;
                    case nameof(BattleUnitPassiveDetail.OnCheckEndBattle): handler = nameof(AfterCheckEnd); break;
                    case nameof(BattleObjectManager.Clear):
                        prefix = new HarmonyMethod(typeof(GrantScripts), nameof(BeforeClear));
                        handler = nameof(AfterClear);
                        break;
                }
                try
                {
                    harmony.Patch(target, prefix,
                        new HarmonyMethod(typeof(GrantScripts), handler) { priority = Priority.Last });
                }
                catch (Exception error) { Catalog.Warn("grantscript event " + target.Name, error); }
            }
        }

        private static void Subscribe(Listener listener)
        {
            var methods = listener.Type.GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .Where(m => m.DeclaringType != typeof(PassiveAbilityBase) &&
                    m.GetBaseDefinition().DeclaringType == typeof(PassiveAbilityBase))
                .OrderBy(m => m.GetParameters().Length);
            foreach (var method in methods)
            {
                var target = Target(method);
                if (target == null) continue;
                if (!Events.TryGetValue(target, out var callbacks))
                    Events.Add(target, callbacks = new List<(Listener, MethodInfo, bool)>());
                callbacks.Add((listener, method, method.GetParameters().Length > 0));
            }
        }

        private static MethodInfo Target(MethodInfo callback)
        {
            string name = callback.Name;
            switch (name)
            {
                // Init on the native list runs before enterTheBattle is set. Bind
                // at the first registered unit event, after all native initializers.
                case nameof(PassiveAbilityBase.Init):
                    return AccessTools.Method(typeof(BattleUnitPassiveDetail), nameof(BattleUnitPassiveDetail.OnUnitCreated));
                // These are list maintenance passes, not events for every passive.
                case nameof(PassiveAbilityBase.OnCreated):
                case nameof(PassiveAbilityBase.OnDestroyed):
                    return null;
                case nameof(PassiveAbilityBase.OnEndBattlePhase):
                    return AccessTools.Method(typeof(BattleObjectManager), nameof(BattleObjectManager.Clear));
                case nameof(PassiveAbilityBase.OnStartOneSidePlay):
                    name = nameof(BattleUnitPassiveDetail.OnStartOneSideAction);
                    break;
                case nameof(PassiveAbilityBase.OnEndParrying):
                    // The same detail method calls both overloads, parameterless first.
                    return AccessTools.Method(typeof(BattleUnitPassiveDetail), name);
                default:
                    if (!name.StartsWith("On", StringComparison.Ordinal) &&
                        !name.StartsWith("Before", StringComparison.Ordinal) &&
                        !name.StartsWith("After", StringComparison.Ordinal) &&
                        name != nameof(PassiveAbilityBase.ChangeDiceResult)) return null;
                    break;
            }
            return typeof(BattleUnitPassiveDetail).GetMethod(name, callback.GetParameters().Select(p => p.ParameterType).ToArray());
        }

        private static void AfterEvent(BattleUnitModel ____self, MethodBase __originalMethod, object[] __args) =>
            Dispatch(____self, __originalMethod, __args);

        // Harmony's __args snapshots ref arguments on entry and writes them back.
        // Read the final values by value and give each checker a private copy.
        private static void AfterDice(BattleUnitModel ____self, MethodBase __originalMethod, BattleDiceBehavior __0, int __1) =>
            Dispatch(____self, __originalMethod, new object[] { __0, __1 }, true);

        private static void AfterCheckEnd(BattleUnitModel ____self, MethodBase __originalMethod, bool __0, bool __1) =>
            Dispatch(____self, __originalMethod, new object[] { __0, __1 }, true);

        // OnEndBattlePhase is called directly inside Clear, which empties the unit list.
        private static void BeforeClear(BattleObjectManager __instance, out List<BattleUnitModel> __state) =>
            __state = __instance.GetList(Faction.Player);

        private static void AfterClear(MethodBase __originalMethod, List<BattleUnitModel> __state)
        {
            if (__state != null)
                foreach (var owner in __state) Dispatch(owner, __originalMethod, null);
        }

        private static void Dispatch(BattleUnitModel owner, MethodBase target, object[] args, bool copy = false)
        {
            var checks = ReceptionRewards.ChecksFor(owner);
            if (checks == null) return;
            foreach (var call in Events[target])
            {
                var parameters = call.HasArgs ? args : null;
                if (copy && parameters != null) parameters = (object[])parameters.Clone();
                checks.Invoke(owner, call.Listener, call.Callback, parameters);
            }
        }

        private bool HasReward(LorId id) => rewards.IsQueued(unit, id) || BattleSymbols.HasSymbol(unit.unitData, id);

        private void Invoke(BattleUnitModel owner, Listener listener, MethodInfo callback, object[] args)
        {
            var symbol = listener.Symbol;
            if (HasReward(symbol.Id)) return;
            if (!instances.TryGetValue(listener, out var state)) instances.Add(listener, state = new Instance());
            if (state.Running || state.Failed) return;
            state.Running = true;
            try
            {
                if (state.Script == null)
                {
                    state.Script = (PassiveAbilityBase)Activator.CreateInstance(listener.Type);
                    state.Script.id = symbol.Id;
                    state.Script.name = symbol.Name;
                    state.Script.desc = symbol.Description;
                }
                var script = state.Script;
                if (!script.isActiavted) return;
                // A new model is created on each Act, but the librarian's progress survives.
                if (script.Owner != owner)
                {
                    script.Init(owner);
                    if (HasReward(symbol.Id)) return;
                }
                if (callback.Name != nameof(PassiveAbilityBase.Init))
                    callback.Invoke(script, args);
            }
            catch (Exception error)
            {
                state.Failed = true;
                Catalog.Warn("grantscript " + listener.Type.FullName + "." + callback.Name, error);
            }
            finally { state.Running = false; }
        }
    }
}
