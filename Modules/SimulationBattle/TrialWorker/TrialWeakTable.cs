using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace BEPFTU.SimulationBattle
{
    // The live game only probes keys already rooted by its combat snapshot. Copy key/value
    // associations, never CLR weak handles or references to unrelated games and old battles.
    internal abstract class TrialWeakTable
    {
        internal int NextKey;
        internal abstract object Instance { get; }
        internal abstract bool Find(object key, out object value);
        internal abstract Action RestoreAction();

        internal static TrialWeakTable For(object table)
        {
            var reader = typeof(Table<,>).MakeGenericType(table.GetType().GetGenericArguments());
            return (TrialWeakTable)Activator.CreateInstance(reader, new[] { table });
        }

        private sealed class Table<TKey, TValue> : TrialWeakTable where TKey : class where TValue : class
        {
            private readonly ConditionalWeakTable<TKey, TValue> table;
            internal override object Instance => table;
            public Table(ConditionalWeakTable<TKey, TValue> table) { this.table = table; }

            internal override bool Find(object key, out object value)
            {
                if (key is TKey candidate && table.TryGetValue(candidate, out var found))
                {
                    value = found;
                    return true;
                }
                value = null;
                return false;
            }

            internal override Action RestoreAction()
            {
                // Only the worker calls this on fresh, deserialized tables. The game's Mono
                // exposes Keys and Clear internally, the desktop runtime uses the same names.
                var type = table.GetType();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var keys = type.GetProperty("Keys", flags);
                var original = ((IEnumerable<TKey>)keys.GetValue(table, null)).Select(key =>
                {
                    table.TryGetValue(key, out var value);
                    return new KeyValuePair<TKey, TValue>(key, value);
                }).ToList();
                var clear = type.GetMethod("Clear", flags);
                return () =>
                {
                    if (clear != null) clear.Invoke(table, null);
                    else foreach (var key in (IEnumerable<TKey>)keys.GetValue(table, null)) table.Remove(key);
                    foreach (var item in original) table.Add(item.Key, item.Value);
                };
            }
        }
    }
}
