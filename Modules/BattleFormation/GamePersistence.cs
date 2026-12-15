using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BEPFTU.Base;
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
                    try { FormationStore.Migrate(); }
                    catch (Exception error) { UnityEngine.Debug.LogWarning("[BattleFormation] " + error); }
                }
                original(success);
            };
        }
    }

    [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
    internal static class NewLibrary
    {
        private static void Postfix()
        {
            FormationStore.Load(null);
            GamePersistence.ActiveSlot = 1;
        }
    }

    [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.LoadFromSaveData))]
    internal static class LoadLibrary
    {
        private static void Postfix(SaveData data) => FormationStore.Load(data);
    }

    [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.SavePlayData))]
    internal static class SaveLibrary
    {
        [HarmonyAfter(ModPaths.PackageId + ".pageappend")]
        private static void Prefix(SaveData savedata)
        {
            if (!ExplorationServices.Active) FormationStore.Save(savedata);
        }
    }

    [HarmonyPatch]
    internal static class CheckDiskWrite
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(PlatformCore_steam), nameof(PlatformCore_steam.SavePlayData));
            yield return AccessTools.DeclaredMethod(typeof(PlatformCore_default), nameof(PlatformCore_default.SavePlayData));
        }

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
