using System;
using System.Collections.Generic;
using System.Reflection;
using GameSave;
using HarmonyLib;

namespace BEPFTU.SwapLibrarian
{
    internal static class SwapSave
    {
        private static int slot = 1;
        [ThreadStatic] private static Action<bool> observe;

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
        private static class NewLibrary
        {
            private static void Prefix() => slot = 1;
        }

        [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.LoadPlayDataFromSaveFile))]
        private static class LoadedSlot
        {
            private static void Prefix(int slot, ref Action<bool> callback)
            {
                var original = callback;
                callback = success =>
                {
                    if (success) SwapSave.slot = slot;
                    original(success);
                };
            }
        }

        // SavePlayData reports dispatch success even if the platform fails to write.
        internal static bool Write()
        {
            var previous = observe;
            bool? written = null;
            observe = success => written = success;
            try { return Singleton<SaveManager>.Instance.SavePlayData(slot) && written != false; }
            finally { observe = previous; }
        }

        [HarmonyPatch]
        private static class CheckWrite
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(PlatformCore_steam), nameof(PlatformCore_steam.SavePlayData));
                yield return AccessTools.DeclaredMethod(typeof(PlatformCore_default), nameof(PlatformCore_default.SavePlayData));
            }

            private static void Prefix(ref Action<bool> callback)
            {
                var observer = observe;
                if (observer == null) return;
                var original = callback;
                callback = success => { observer(success); original(success); };
            }
        }
    }
}
