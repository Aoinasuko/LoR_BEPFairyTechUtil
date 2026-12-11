using System;
using System.IO;
using GameSave;
using UnityEngine;

namespace BEPPageAppend
{
    internal static class CompositionPersistence
    {
        internal const string RevisionKey = Entry.PackageId + ".revision.v2";
        private const string OriginalRevisionKey = Entry.LegacyPackageId + ".revision.v2";
        [ThreadStatic] internal static int? ReadingSlot;
        private static string unavailableRevision;
        private static Migration pending;
        private static bool migrationFailed;
        internal static string StorageWarning => unavailableRevision == null ? null : L10n.Get("CoreStorageWarning");
        internal static string MigrationWarning => migrationFailed ? L10n.Get("CoreMigrationWarning") : null;

        internal static void Reset()
        {
            ExtendedAttribution.Reset();
            CoreFusionPersistence.Reset();
            unavailableRevision = null;
            pending = null;
            migrationFailed = false;
        }

        internal static SaveData PrepareLoad(SaveData source)
        {
            ExtendedAttribution.Reset();
            CoreFusionPersistence.Reset();
            var custom = source.GetData("customStorage");
            var revision = custom?.GetData(RevisionKey) ?? custom?.GetData(OriginalRevisionKey);
            if (revision != null)
            {
                try
                {
                    var payload = Sidecar.Read(revision.GetStringSelf());
                    var runtime = Clone(source);
                    Restore(runtime, payload);
                    return runtime;
                }
                catch (Exception ex)
                {
                    CompositionStore.Reset();
                    CoreFusionPersistence.Reset();
                    unavailableRevision = revision.GetStringSelf() ?? "";
                    Debug.LogWarning("[PageAppend] " + StorageWarning + " " + ex);
                    return source;
                }
            }

            var legacy = SaveProjection.EmbeddedRecipes(custom);
            if (legacy == null || legacy.GetListCount() == 0) return source;
            var clean = Clone(source);
            var migration = new Migration(CompositionStore.ActiveSlot, source, clean,
                MakePayload(legacy, SaveProjection.Extract(clean)));
            var restored = Clone(clean);
            Restore(restored, migration.Payload);
            pending = migration;
            return restored;
        }

        internal static void CompleteLoad(int slot, bool success)
        {
            if (!success) return;
            CompositionStore.ActiveSlot = slot;
            if (pending == null || pending.Slot != slot) return;
            pending.Loaded = true;
            try { CommitMigration(); }
            catch (Exception ex)
            {
                migrationFailed = true;
                Debug.LogWarning("[PageAppend] " + MigrationWarning + " " + ex);
            }
        }

        internal static void PrepareSave(int slot, SaveData root)
        {
            var trace = CreationSaveLog.Attempt;
            trace?.Stage("save.prepare", typeof(PlatformManager), nameof(PlatformManager.SavePlayData));
            // The slot's last native save must keep pointing at committed data if a write fails.
            if (pending != null)
            {
                trace?.Stage("save.legacyMigration", typeof(CompositionPersistence), nameof(CommitMigration));
                if (!pending.Loaded) throw new InvalidOperationException(L10n.Get("CoreLoadingLegacySave"));
                CommitMigration();
            }
            string revision = unavailableRevision;
            bool hasSidecar = CompositionStore.HasHistory || ExtendedAttribution.HasData || CoreFusionStore.Recipes.Count != 0;
            if (hasSidecar || SaveProjection.HasGeneratedPackage(root))
            {
                trace?.Stage("save.projectInventoryAndDecks", typeof(SaveProjection), nameof(SaveProjection.Extract));
                var cores = CoreFusionPersistence.Extract(root);
                var pages = SaveProjection.Extract(root);
                if (revision == null && hasSidecar)
                {
                    trace?.Stage("save.exportRecipesAndAttributions", typeof(CompositionPersistence), nameof(MakePayload));
                    var payload = MakePayload(CompositionStore.ExportRecipes(), pages);
                    if (cores.GetListCount() > 0) payload.AddData("coreFusionPairs", cores);
                    trace?.Stage("save.writeSidecar", typeof(Sidecar), nameof(Sidecar.Write));
                    revision = Sidecar.Write(slot, payload);
                }
            }
            trace?.Stage("save.linkSidecar", typeof(CompositionPersistence), nameof(SetRevision));
            SetRevision(root, revision);
            trace?.Stage("save.platformDispatch", typeof(PlatformManager), nameof(PlatformManager.SavePlayData));
        }

        private static void CommitMigration()
        {
            var migration = pending;
            var revision = Sidecar.Write(migration.Slot, migration.Payload);
            var trace = CreationSaveLog.Attempt;
            trace?.Stage("save.linkLegacySidecar", typeof(CompositionPersistence), nameof(SetRevision));
            SetRevision(migration.Clean, revision);
            trace?.Stage("save.commitLegacyMigration", typeof(LegacyMigration), nameof(LegacyMigration.Commit));
            LegacyMigration.Commit(migration.Slot, migration.Original, migration.Clean);
            pending = null;
            migrationFailed = false;
        }

        private static void SetRevision(SaveData root, string token)
        {
            var custom = root.GetData("customStorage");
            custom?.GetDictionarySelf().Remove(RevisionKey);
            custom?.GetDictionarySelf().Remove(OriginalRevisionKey);
            custom?.GetDictionarySelf().Remove(SaveProjection.LegacyRecipes);
            custom?.GetDictionarySelf().Remove(SaveProjection.OriginalRecipes);
            if (token == null) return;
            if (custom == null) root.AddData("customStorage", custom = new SaveData());
            custom.AddData(RevisionKey, new SaveData(token));
        }

        private static SaveData MakePayload(SaveData recipes, SaveData pages)
        {
            var payload = new SaveData();
            payload.AddData("recipes", recipes);
            payload.AddData("pages", pages);
            if (ExtendedAttribution.HasData) payload.AddData("attribution", ExtendedAttribution.Export());
            return payload;
        }

        private static void Restore(SaveData runtime, SaveData payload)
        {
            var recipes = payload.GetData("recipes");
            var pages = payload.GetData("pages");
            if (recipes?.GetDataType() != SaveDataType.List || pages?.GetDataType() != SaveDataType.Dictionary ||
                pages.GetData("inventory")?.GetDataType() != SaveDataType.List ||
                pages.GetData("decks")?.GetDataType() != SaveDataType.List)
                throw new InvalidDataException(L10n.Get("CoreUnreadableSaveFormat"));
            CompositionStore.RestoreRecipes(recipes);
            SaveProjection.Restore(runtime, pages);
            CoreFusionPersistence.Restore(runtime, payload.GetData("coreFusionPairs"));
            ExtendedAttribution.QueueRestore(payload.GetData("attribution"));
        }

        private static SaveData Clone(SaveData source)
        {
            // The game's SaveData.Copy omits unsigned long values used by older workshop data.
            var copy = new SaveData();
            copy.LoadFromSerializedData(source.GetSerializedData());
            return copy;
        }

        private sealed class Migration
        {
            internal readonly int Slot;
            internal readonly SaveData Original, Clean, Payload;
            internal bool Loaded;
            internal Migration(int slot, SaveData original, SaveData clean, SaveData payload)
            {
                Slot = slot;
                Original = original;
                Clean = clean;
                Payload = payload;
            }
        }
    }
}
