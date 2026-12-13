using System;
using System.Collections.Generic;
using System.Reflection;
using GameSave;
using HarmonyLib;

namespace BEPFTU.RuinaDuelPatch
{
    // SaveManager fills the reverse table on load, but builds the forward table
    // independently on save. RuinaDuel consults both when converting LorIds.
    // A stale reverse entry can silently resolve a newly allocated number to a
    // completely unrelated workshop. Keep both tables local to one synchronous
    // conversion, including fingerprinting and local battle-copy construction.
    internal sealed class PackageScope : IDisposable
    {
        private static readonly FieldInfo Forward = AccessTools.Field(typeof(SaveManager), "_packageIdTable");
        private static readonly FieldInfo Reverse = AccessTools.Field(typeof(SaveManager), "_packageIdTableReverse");
        private static readonly FieldInfo Index = AccessTools.Field(typeof(SaveManager), "_packageIdIndex");
        private readonly SaveManager manager = Singleton<SaveManager>.Instance;
        private readonly object forward, reverse, index;

        internal PackageScope()
        {
            forward = Forward.GetValue(manager);
            reverse = Reverse.GetValue(manager);
            index = Index.GetValue(manager);
            Forward.SetValue(manager, new Dictionary<string, int>());
            Reverse.SetValue(manager, new Dictionary<int, string>());
            Index.SetValue(manager, 1);
        }

        public void Dispose()
        {
            Forward.SetValue(manager, forward);
            Reverse.SetValue(manager, reverse);
            Index.SetValue(manager, index);
        }
    }
}
