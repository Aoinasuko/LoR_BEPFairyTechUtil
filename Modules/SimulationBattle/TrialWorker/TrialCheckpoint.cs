using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    // Used only inside the private trial player. Keep model identities (including keys in mod
    // dictionaries) stable and restore the contents of every deserialized mutable object.
    internal sealed class TrialCheckpoint
    {
        private sealed class Identity : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }

        private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Dictionary<Type, Action<object, object>> Copiers = new Dictionary<Type, Action<object, object>>();
        private readonly List<Action> resets = new List<Action>();
        private readonly List<Func<bool>> intact = new List<Func<bool>>();
        private readonly HashSet<object> captured = new HashSet<object>(new Identity());

        internal TrialCheckpoint(List<object> nodes)
        {
            foreach (var node in nodes) Capture(node);
            captured.Clear();
        }

        internal bool Restore()
        {
            foreach (var check in intact) if (!check()) return false;
            foreach (var reset in resets) reset();
            return true;
        }

        private void Capture(object node)
        {
            if (node == null || !captured.Add(node)) return;
            if (node is Array live)
            {
                // Array.Clone preserves all dimensions, bounds and value-type elements.
                var saved = (Array)live.Clone();
                if (saved.Length > 0) resets.Add(() => Array.Copy(saved, saved.GetLowerBound(0), live, live.GetLowerBound(0), saved.Length));
                return;
            }
            var view = node as BattleUnitView;
            if (!ReferenceEquals(view, null))
            {
                CaptureView(view);
                return;
            }

            var type = node.GetType();
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ConditionalWeakTable<,>))
            {
                resets.Add(TrialWeakTable.For(node).RestoreAction());
                return;
            }
            var copy = Clone.Invoke(node, null);
            if (!Copiers.TryGetValue(type, out var assign))
                Copiers[type] = assign = CreateCopier(type);
            resets.Add(() => assign(node, copy));
            // Dictionaries/lists/sets were rebuilt by public insertion. Their backing arrays
            // and sorted-tree nodes were not stream nodes. Preserve their private topology too.
            if ((type.Namespace ?? "").StartsWith("System.Collections", StringComparison.Ordinal))
                for (var t = type; t != null && t != typeof(object); t = t.BaseType)
                    foreach (var f in Fields(t))
                    {
                        if (f.FieldType.IsValueType || f.FieldType == typeof(string)) continue;
                        var value = f.GetValue(node);
                        if (value is Array || (value?.GetType().Namespace ?? "").StartsWith("System.Collections", StringComparison.Ordinal))
                            Capture(value);
                    }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CaptureView(BattleUnitView view)
        {
            var tr = view.transform;
            var position = tr.position;
            var rotation = tr.rotation;
            var scale = tr.localScale;
            int components = view.GetComponents<Component>().Length;
            intact.Add(() => view && !view.gameObject.activeSelf && tr.childCount == 0 &&
                tr.parent == null && view.GetComponents<Component>().Length == components);
            resets.Add(() => { tr.position = position; tr.rotation = rotation; tr.localScale = scale; });
            // Keep Unity's native handle and restore only this component's script fields.
            for (var t = view.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (var field in Fields(t))
                {
                    var saved = field.GetValue(view);
                    resets.Add(() => field.SetValue(view, saved));
                }
        }

        private static FieldInfo[] Fields(Type t) => t.GetFields(BindingFlags.Instance | BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        private static Action<object, object> CreateCopier(Type type)
        {
            var method = new DynamicMethod("RestoreTrialFields", typeof(void), new[] { typeof(object), typeof(object) },
                typeof(TrialCheckpoint).Module, true);
            var il = method.GetILGenerator();
            for (var t = type; t != null && t != typeof(object); t = t.BaseType)
                foreach (var field in Fields(t))
                {
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Castclass, type);
                    il.Emit(OpCodes.Ldarg_1);
                    il.Emit(OpCodes.Castclass, type);
                    il.Emit(OpCodes.Ldfld, field);
                    il.Emit(OpCodes.Stfld, field);
                }
            il.Emit(OpCodes.Ret);
            return (Action<object, object>)method.CreateDelegate(typeof(Action<object, object>));
        }
    }
}
