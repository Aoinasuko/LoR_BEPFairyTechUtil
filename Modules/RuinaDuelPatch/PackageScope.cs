using System;
using System.Collections.Generic;
using DeviceOfHermes;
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
        private static readonly AccessTools.FieldRef<SaveManager, Dictionary<string, int>> Forward =
            typeof(SaveManager).FieldRefAccess<Dictionary<string, int>>("_packageIdTable");
        private static readonly AccessTools.FieldRef<SaveManager, Dictionary<int, string>> Reverse =
            typeof(SaveManager).FieldRefAccess<Dictionary<int, string>>("_packageIdTableReverse");
        private static readonly AccessTools.FieldRef<SaveManager, int> Index =
            typeof(SaveManager).FieldRefAccess<int>("_packageIdIndex");
        private readonly SaveManager manager = Singleton<SaveManager>.Instance;
        private readonly Dictionary<string, int> forward;
        private readonly Dictionary<int, string> reverse;
        private readonly int index;

        internal PackageScope()
        {
            forward = Mem.Replace(ref Forward(manager), new Dictionary<string, int>());
            reverse = Mem.Replace(ref Reverse(manager), new Dictionary<int, string>());
            index = Mem.Replace(ref Index(manager), 1);
        }

        public void Dispose()
        {
            Forward(manager) = forward;
            Reverse(manager) = reverse;
            Index(manager) = index;
        }
    }
}
