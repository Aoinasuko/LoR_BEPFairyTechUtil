using System;
using System.Collections.Generic;
using System.IO;
using BEPPageAppend;
using GameSave;
using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;

namespace BEPFTU.Base
{
    // With PageAppend off there is no crafting code or recipe registration. Project
    // only the stock/decks. Carry the other sections of the same revision verbatim.
    internal static class DisabledAppend
    {
        private const string Key = PageProtection.AppendId + ".revision.v2";
        private const string OldKey = PageProtection.LegacyAppendId + ".revision.v2";
        private static readonly HashSet<LorId> Ingredients = new HashSet<LorId>();
        private static SaveData payload;
        internal static bool IsIngredient(LorId id) => Ingredients.Contains(id);

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
        private static class NewLibrary
        {
            private static void Prefix(LibraryModel __instance)
            {
                Reset();
                // Ruina reuses CustomStorage across libraries and merges keys on load.
                // Clear only our own links, even when the corresponding DLL is off.
                var storage = (Dictionary<string, SaveData>)typeof(CustomSaveStorageModel).Field("_storage")
                    .GetValue(__instance.CustomStorage);
                foreach (string key in new[] { Key, OldKey, SaveProjection.LegacyRecipes, SaveProjection.OriginalRecipes,
                    "bep.fairytechutil.exploration.v1", "bep.fairytechutil.exploration.campaign.v1",
                    "bep.fairytechutil.exploration.campaign.v2",
                    "bep.bepraidbattle.progress.v1", "bep.fairytechutil.raid.revision.v1",
                    "bep.savebattleformation.slots.v1", "bep.fairytechutil.formations.profile.v1" })
                    storage.Remove(key);
            }
        }

        internal static void Reset()
        {
            payload = null;
            Ingredients.Clear();
            PageProtection.Reset();
            SaveProjection.Reset();
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.LoadFromSaveData))]
        private static class Restore
        {
            [HarmonyPriority(Priority.First)]
            [HarmonyBefore(ModPaths.PackageId + ".pageappend", ModPaths.PackageId + ".custombattlesymbol")]
            private static void Prefix(ref SaveData data)
            {
                if (PageProtection.IsRegistered != null) return;
                try { data = Load(data); }
                catch (Exception error)
                {
                    // The input and the linked file are still intact.
                    Reset();
                    Debug.LogWarning("[BEPFTU] Cannot restore stored pages. " + error);
                }
            }
        }

        internal static SaveData Load(SaveData source, string folder = null)
        {
            var storage = source.GetData("customStorage");
            var token = storage?.GetData(Key) ?? storage?.GetData(OldKey);
            var legacy = SaveProjection.EmbeddedRecipes(storage);
            if (token == null && (legacy == null || legacy.GetListCount() == 0)) return source;
            var runtime = new SaveData();
            runtime.LoadFromSerializedData(source.GetSerializedData());
            SaveData snapshot;
            if (token == null)
            {
                snapshot = new SaveData();
                snapshot.AddData("recipes", legacy);
                snapshot.AddData("pages", SaveProjection.Extract(runtime));
            }
            else snapshot = Sidecar.ReadFrom(folder ?? ModPaths.SaveFolder("PageAppend"), token.GetStringSelf());
            var pages = snapshot.GetData("pages");
            if (snapshot.GetData("recipes")?.GetDataType() != SaveDataType.List ||
                pages?.GetData("inventory")?.GetDataType() != SaveDataType.List ||
                pages.GetData("decks")?.GetDataType() != SaveDataType.List)
                throw new InvalidDataException("Invalid PageAppend revision.");
            var pairs = snapshot.GetData("coreFusionPairs");
            if (pairs != null)
                foreach (SaveData pair in pairs)
                    foreach (string field in new[] { "base", "material" })
                    {
                        var row = pair.GetData(field);
                        if (row?.GetData("package") != null && row.GetInt("id") > 0)
                            Ingredients.Add(new LorId(row.GetString("package"), row.GetInt("id")));
                    }
            SaveProjection.Restore(runtime, pages);
            payload = snapshot;
            return runtime;
        }

        [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.SavePlayData))]
        private static class Project
        {
            private static void Prefix(int slot, SaveData savedata)
            {
                if (PageProtection.IsRegistered == null) Save(slot, savedata);
            }
        }

        internal static void Save(int slot, SaveData root, string folder = null)
        {
            if (payload == null) return;
            var pages = SaveProjection.Extract(root);
            payload.GetDictionarySelf()["pages"] = pages;
            string token = Sidecar.WriteTo(folder ?? ModPaths.SaveFolder("PageAppend"), slot, payload);
            var storage = root.GetData("customStorage");
            if (storage == null) root.AddData("customStorage", storage = new SaveData());
            var entries = storage.GetDictionarySelf();
            entries.Remove(Key);
            entries.Remove(OldKey);
            entries.Remove(SaveProjection.LegacyRecipes);
            entries.Remove(SaveProjection.OriginalRecipes);
            storage.AddData(Key, new SaveData(token));
        }
    }
}
