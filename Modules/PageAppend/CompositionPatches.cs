using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
    internal static class ClearCompositionOnNewLibrary
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix()
        {
            CompositionStore.ActiveSlot = CompositionPersistence.ReadingSlot ?? 1;
            CompositionStore.Reset();
            CompositionPersistence.Reset();
        }
    }

    [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.LoadPlayDataFromSaveFile))]
    internal static class RememberLoadedSaveSlot
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(int slot, ref Action<bool> callback)
        {
            var original = callback;
            callback = success =>
            {
                CompositionPersistence.CompleteLoad(slot, success);
                original(success);
            };
        }
    }

    [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.LoadFromSaveData))]
    internal static class RestoreCompositionBeforeInventory
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(ref SaveData data) { data = CompositionPersistence.PrepareLoad(data); }

        [HarmonyPriority(Priority.Last)]
        private static void Postfix() { ExtendedAttribution.RestoreAfterBooks(); }
    }

    [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.LoadPlayData))]
    internal static class IdentifyCompositionSlot
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(int slot, ref Action<SaveData> callback)
        {
            var original = callback;
            callback = data =>
            {
                int? previous = CompositionPersistence.ReadingSlot;
                CompositionPersistence.ReadingSlot = slot;
                try { original(data); }
                finally { CompositionPersistence.ReadingSlot = previous; }
            };
        }
    }

    [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.SavePlayData))]
    internal static class SeparateCompositionBeforeSave
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(int slot, SaveData savedata)
        {
            try { CompositionPersistence.PrepareSave(slot, savedata); }
            catch (Exception ex) when (CreationSaveLog.Attempt != null)
            {
                // SaveManager converts this exception to false before the creation caller sees it.
                CreationSaveLog.Attempt.Detail("save.exception", ex);
                throw;
            }
        }
    }

    [HarmonyPatch(typeof(PlatformCore_steam), nameof(PlatformCore_steam.SavePlayData))]
    internal static class CheckCompositionSave
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(ref Action<bool> callback)
        {
            var observe = CompositionStore.ObserveSteamSave;
            if (observe == null) return;
            CreationSaveLog.Attempt?.Stage("save.steamWrite", typeof(PlatformCore_steam), nameof(PlatformCore_steam.SavePlayData));
            var original = callback;
            callback = success =>
            {
                observe(success);
                original(success);
            };
        }
    }

    [HarmonyPatch(typeof(BookModel), nameof(BookModel.GetOnlyCards))]
    internal static class IncludeComposedExclusivePages
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(ref List<DiceCardXmlInfo> __result)
        {
            __result = CompositionStore.IncludeExclusivePages(__result);
        }
    }

    [HarmonyPatch(typeof(BookModel), nameof(BookModel.AddCardFromInventoryToCurrentDeck))]
    internal static class UseExclusivePagesWhenEquipping
    {
        [HarmonyPriority(Priority.Last)]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            // Most callers use the public getter. This equip check alone reads its backing field.
            var originals = AccessTools.Field(typeof(BookModel), "_onlyCards");
            var getter = AccessTools.Method(typeof(BookModel), nameof(BookModel.GetOnlyCards));
            // An iterator type referencing Harmony prevents Ruina from discovering this mod
            // when it scans our assembly before the localization manager's HarmonyX.
            var result = new List<CodeInstruction>(instructions);
            foreach (var instruction in result)
            {
                if (instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, originals))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = getter;
                }
            }
            return result;
        }
    }
}
