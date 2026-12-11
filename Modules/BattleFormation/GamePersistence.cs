using System;
using System.IO;
using GameSave;
using HarmonyLib;

namespace BEPSaveBattleFormation
{
    internal static class GamePersistence
    {
        internal static int ActiveSlot = 1;
        [ThreadStatic] internal static Action<bool> ObserveWrite;

        internal static void Save()
        {
            // SaveManager reports successful dispatch even when the synchronous Steam
            // backend reports a disk error. Read both results before acknowledging a save.
            bool? written = null;
            var previous = ObserveWrite;
            ObserveWrite = success => written = success;
            try
            {
                if (!Singleton<SaveManager>.Instance.SavePlayData(ActiveSlot) || written == false)
                    throw new IOException("The game could not save slot " + ActiveSlot);
            }
            finally { ObserveWrite = previous; }
        }
    }

    [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.LoadPlayDataFromSaveFile))]
    internal static class RememberSaveSlot
    {
        private static void Prefix(int slot, ref Action<bool> callback)
        {
            var original = callback;
            callback = success =>
            {
                if (success)
                {
                    GamePersistence.ActiveSlot = slot;
                    try { FormationStore.Migrate(LibraryModel.Instance.CustomStorage); }
                    catch (Exception error) { UnityEngine.Debug.LogWarning("[BattleFormation] " + error); }
                }
                original(success);
            };
        }
    }

    [HarmonyPatch(typeof(PlatformCore_steam), nameof(PlatformCore_steam.SavePlayData))]
    internal static class CheckDiskWrite
    {
        private static void Prefix(ref Action<bool> callback)
        {
            var observe = GamePersistence.ObserveWrite;
            if (observe == null) return;
            var original = callback;
            callback = success =>
            {
                observe(success);
                original(success);
            };
        }
    }
}
