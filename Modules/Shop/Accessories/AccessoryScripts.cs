using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using UnityEngine;

namespace BEPLibraryShop
{
    internal sealed class AccessoryScript
    {
        private readonly ConstructorInfo constructor;
        internal readonly AccessoryEffect Stats;

        internal AccessoryScript(Type type)
        {
            if (!type.IsVisible || type.IsAbstract || type.ContainsGenericParameters ||
                !typeof(AccessoryEffect).IsAssignableFrom(type))
                throw new InvalidDataException(type.FullName + " must be a public concrete BEPLibraryShop.AccessoryEffect.");
            constructor = type.GetConstructor(Type.EmptyTypes) ??
                throw new InvalidDataException(type.FullName + " requires a public parameterless constructor.");
            // Stat queries can precede creation of a BattleUnitModel, and must have no side effects.
            // Also validate that the constructor succeeds before offering this accessory for sale.
            Stats = Create();
        }

        internal AccessoryEffect Create() => (AccessoryEffect)constructor.Invoke(null);
    }

    /// <summary>Simple script names are local to the Assemblies directory of the declaring mod.</summary>
    internal sealed class AccessoryScripts
    {
        private const string Prefix = "BEPAccessories_";
        private static int generation;
        private readonly string owner, folder;
        private readonly Dictionary<string, AccessoryScript> scripts = new Dictionary<string, AccessoryScript>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> warnings = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<Type>> candidates = new Dictionary<string, List<Type>>(StringComparer.Ordinal);
        private readonly HashSet<Assembly> indexedAssemblies = new HashSet<Assembly>();
        private int indexedGeneration = -1;
        private bool incompleteIndex;

        static AccessoryScripts()
        {
            AppDomain.CurrentDomain.AssemblyLoad += (sender, args) => Interlocked.Increment(ref generation);
        }

        internal AccessoryScripts(string owner, string modDirectory)
        {
            this.owner = owner;
            folder = Path.GetFullPath(Path.Combine(modDirectory, "Assemblies")) + Path.DirectorySeparatorChar;
        }

        internal AccessoryScript Resolve(string suffix)
        {
            if (indexedGeneration != Volatile.Read(ref generation)) Refresh();
            if (scripts.TryGetValue(suffix, out var script)) return script;
            string name = Prefix + suffix;
            try
            {
                if (!candidates.TryGetValue(name, out var found))
                    throw new InvalidDataException("Class not found in " + folder);
                if (found.Count != 1)
                    throw new InvalidDataException("Ambiguous classes: " + string.Join(", ", found.Select(t => t.AssemblyQualifiedName)));
                script = new AccessoryScript(found[0]);
                warnings.Remove(suffix);
            }
            catch (Exception e)
            {
                string reason = e.GetBaseException().Message;
                if (!warnings.TryGetValue(suffix, out var last) || last != reason)
                    Debug.LogWarning("[B.E.P LibraryShop] " + owner + " / " + name + ": " + reason);
                warnings[suffix] = reason;
            }
            scripts[suffix] = script;
            return script;
        }

        private void Refresh()
        {
            indexedGeneration = Volatile.Read(ref generation);
            var owned = AppDomain.CurrentDomain.GetAssemblies().Where(IsOwned).ToArray();
            if (!incompleteIndex && indexedAssemblies.SetEquals(owned)) return;
            indexedAssemblies.Clear();
            indexedAssemblies.UnionWith(owned);
            candidates.Clear();
            scripts.Clear();
            incompleteIndex = false;
            foreach (var assembly in owned)
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e)
                {
                    // A separately loaded dependency may make more classes available next time.
                    types = e.Types;
                    incompleteIndex = true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[B.E.P LibraryShop] Reading " + assembly.FullName + ": " + e.Message);
                    incompleteIndex = true;
                    continue;
                }
                foreach (var type in types)
                {
                    if (type == null || !type.Name.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                    if (!candidates.TryGetValue(type.Name, out var found))
                        candidates.Add(type.Name, found = new List<Type>());
                    found.Add(type);
                }
            }
        }

        private bool IsOwned(Assembly assembly)
        {
            // Assembly.LoadFile in the native mod loader preserves this path, even when the
            // CLR has satisfied a dependency before the mod's own initializer runs.
            if (assembly == typeof(Entry).Assembly) return owner == Entry.PackageId;
            if (assembly.IsDynamic) return false;
            try
            {
                string location = assembly.Location;
                return !string.IsNullOrEmpty(location) &&
                    Path.GetFullPath(location).StartsWith(folder, StringComparison.OrdinalIgnoreCase);
            }
            catch (NotSupportedException) { return false; }
        }
    }
}
