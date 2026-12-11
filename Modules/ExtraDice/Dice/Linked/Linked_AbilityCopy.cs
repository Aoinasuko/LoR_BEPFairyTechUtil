using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace BEPKeywordSet
{
    internal static class Linked_AbilityCopy
    {
        private static readonly MethodInfo Clone = AccessTools.DeclaredMethod(typeof(object), "MemberwiseClone");
        private static readonly Dictionary<Type, FieldInfo[]> ReferenceFields = new Dictionary<Type, FieldInfo[]>();

        // Some mods add configured abilities with constructor arguments. Preserve that
        // configuration and bind the copy to the receiver before any native callbacks.
        internal static DiceCardAbilityBase Copy(DiceCardAbilityBase source,
            Dictionary<DiceCardAbilityBase, DiceCardAbilityBase> copies, BattleDiceBehavior receiver)
        {
            if (copies.TryGetValue(source, out var copy)) return copy;
            copy = (DiceCardAbilityBase)Clone.Invoke(source, null);
            copies.Add(source, copy);
            copy.behavior = receiver;
            foreach (var field in GetReferenceFields(source.GetType()))
            {
                var value = field.GetValue(source);
                // Page Inscription's range adapter, for example, wraps a sibling die
                // ability. Both callbacks on this die must see the same copied sibling.
                if (value is DiceCardAbilityBase child) field.SetValue(copy, Copy(child, copies, receiver));
                else if (value is Array array) field.SetValue(copy, array.Clone());
                else if (value != null && value.GetType().IsGenericType)
                {
                    var type = value.GetType();
                    var generic = type.GetGenericTypeDefinition();
                    // Native scripts keep hit decisions and spawned visuals in queues
                    // and lists. The entries are game objects, the container is die-local.
                    if (generic == typeof(List<>) || generic == typeof(Queue<>))
                        field.SetValue(copy, Activator.CreateInstance(type, value));
                    else if (generic == typeof(Dictionary<,>) || generic == typeof(HashSet<>))
                        field.SetValue(copy, Activator.CreateInstance(type, value, type.GetProperty("Comparer").GetValue(value)));
                }
            }
            return copy;
        }

        private static FieldInfo[] GetReferenceFields(Type type)
        {
            if (ReferenceFields.TryGetValue(type, out var fields)) return fields;
            var result = new List<FieldInfo>();
            for (var current = type; current != typeof(DiceCardAbilityBase); current = current.BaseType)
                foreach (var field in current.GetFields(BindingFlags.DeclaredOnly | BindingFlags.Instance |
                    BindingFlags.Public | BindingFlags.NonPublic))
                    if (!field.FieldType.IsValueType && field.FieldType != typeof(string)) result.Add(field);
            return ReferenceFields[type] = result.ToArray();
        }
    }
}
