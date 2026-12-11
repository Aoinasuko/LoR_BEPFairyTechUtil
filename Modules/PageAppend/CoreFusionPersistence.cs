using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameSave;
using HarmonyLib;

namespace BEPPageAppend
{
    internal static class CoreFusionPersistence
    {
        // A LibraryModel load can also construct default books and preview models with
        // matching IDs. Only apply a recipe to the actual serialized inventory row.
        private static readonly Dictionary<SaveData, CoreFusionRecipe> pending = new Dictionary<SaveData, CoreFusionRecipe>();
        private static SaveData pendingInventory;
        internal static void Reset()
        {
            pending.Clear();
            pendingInventory = null;
            CoreFusionStore.Recipes.Clear();
        }

        private static SaveData EncodeId(LorId id)
        {
            var node = new SaveData();
            node.AddData("package", new SaveData(id.packageId ?? ""));
            node.AddData("id", new SaveData(id.id));
            return node;
        }

        private static LorId ReadId(SaveData node)
        {
            if (node?.GetData("package") == null || node.GetData("id") == null)
                throw new InvalidDataException("Invalid key page fusion ID.");
            return new LorId(node.GetString("package"), node.GetInt("id"));
        }

        internal static SaveData Extract(SaveData root)
        {
            var records = new SaveData(SaveDataType.List);
            if (CoreFusionStore.Recipes.Count == 0) return records;
            var books = root.GetData("bookInventory")?.GetData("bookList");
            if (books == null) return records;
            var packages = new SaveProjection.PackageIds(root);
            var savedIds = new Dictionary<int, LorId>();
            foreach (SaveData row in books) savedIds[row.GetInt("instanceId")] = packages.Decode(row.GetData("id"));
            foreach (SaveData book in books)
            {
                int instance = book.GetInt("instanceId");
                if (!CoreFusionStore.Recipes.TryGetValue(instance, out var recipe) || savedIds[instance] != recipe.Basis) continue;
                if (!savedIds.TryGetValue(recipe.MaterialInstanceId, out var savedMaterial) || savedMaterial != recipe.Material)
                    throw new InvalidDataException("Missing reserved key page in the save, instance " + recipe.MaterialInstanceId);
                var stored = new SaveData();
                stored.AddData("fusionId", new SaveData(recipe.FusionId));
                stored.AddData("instance", new SaveData(instance));
                stored.AddData("materialInstance", new SaveData(recipe.MaterialInstanceId));
                stored.AddData("originalHp", new SaveData(recipe.OriginalHp));
                stored.AddData("originalResist", new SaveData((int)recipe.OriginalResistance));
                stored.AddData("base", EncodeId(recipe.Basis));
                stored.AddData("material", EncodeId(recipe.Material));
                if (!string.IsNullOrEmpty(recipe.Name)) stored.AddData("name", new SaveData(recipe.Name));
                stored.AddData("hp", new SaveData(recipe.Hp));
                if (recipe.Forbidden)
                {
                    stored.AddData("forbidden", new SaveData(1));
                    stored.AddData("stagger", new SaveData(recipe.Break));
                    stored.AddData("originalStagger", new SaveData(recipe.OriginalBreak));
                }
                stored.AddData("slot", new SaveData(recipe.Resistance));
                stored.AddData("resist", new SaveData((int)recipe.ResistValue));
                var selected = new SaveData(SaveDataType.List);
                foreach (var id in recipe.Passives) selected.AddToList(EncodeId(id));
                stored.AddData("passives", selected);
                if (recipe.Legend != null && !recipe.Legend.IsNone())
                    stored.AddData("legend", EncodeId(recipe.Legend));
                records.AddToList(stored);

                // Both the unmodified game and the mod reconstruct unassigned inherent
                // passives from the active book definition. Keep genuine attribution links.
                var rows = book.GetData("allpassiveList");
                if (rows == null) continue;
                var kept = new SaveData(SaveDataType.List);
                foreach (SaveData row in rows)
                    if (row.GetInt("givebookinstanceid") != instance || row.GetInt("receivebookinstanceid") != instance)
                        kept.AddToList(row);
                book.GetDictionarySelf()["allpassiveList"] = kept;
            }
            var table = root.GetData("packageIdTable");
            if (table != null)
                foreach (var recipe in CoreFusionStore.Recipes.Values)
                    if (recipe.Legend != null && !recipe.Legend.IsNone())
                        table.GetDictionarySelf().Remove(CoreFusionLore.PassiveId(recipe.Legend).packageId);
            return records;
        }

        internal static void Restore(SaveData root, SaveData records)
        {
            Reset();
            if (records == null) return;
            if (records.GetDataType() != SaveDataType.List) throw new InvalidDataException("Invalid key page fusion data.");
            var books = root.GetData("bookInventory")?.GetData("bookList");
            if (books == null) return;
            var byInstance = new Dictionary<int, SaveData>();
            foreach (SaveData book in books) byInstance[book.GetInt("instanceId")] = book;
            var equipped = new HashSet<int>();
            var floors = root.GetData("floorList");
            if (floors != null)
                foreach (var floor in floors.GetDictionarySelf().Values)
                {
                    var units = floor.GetData("unitList");
                    if (units != null)
                        foreach (SaveData unit in units) equipped.Add(unit.GetInt("bookInstanceId"));
                }
            var packages = new SaveProjection.PackageIds(root);
            var reserved = new HashSet<int>();
            foreach (SaveData stored in records)
            {
                var recipe = new CoreFusionRecipe {
                    FusionId = stored.GetData("fusionId")?.GetStringSelf() ?? Sidecar.Fingerprint(stored).Substring(0, 32),
                    InstanceId = stored.GetInt("instance"), Basis = ReadId(stored.GetData("base")),
                    MaterialInstanceId = stored.GetInt("materialInstance"), OriginalHp = stored.GetInt("originalHp"),
                    OriginalResistance = (AtkResist)stored.GetInt("originalResist"),
                    Material = ReadId(stored.GetData("material")), Name = stored.GetData("name")?.GetStringSelf(), Hp = stored.GetInt("hp"),
                    Resistance = stored.GetInt("slot"), ResistValue = (AtkResist)stored.GetInt("resist")
                };
                if (stored.GetInt("forbidden") == 1)
                {
                    if (stored.GetData("stagger") == null || stored.GetData("originalStagger") == null)
                        throw new InvalidDataException("Missing forbidden key page stagger values.");
                    recipe.Forbidden = true;
                    recipe.Break = stored.GetInt("stagger");
                    recipe.OriginalBreak = stored.GetInt("originalStagger");
                }
                var list = stored.GetData("passives");
                if (recipe.InstanceId <= 0 || recipe.MaterialInstanceId <= 0 || recipe.InstanceId == recipe.MaterialInstanceId ||
                    recipe.Hp <= 0 || recipe.Resistance < -1 || recipe.Resistance > 5 ||
                    list?.GetDataType() != SaveDataType.List)
                    throw new InvalidDataException("Invalid key page fusion recipe.");
                foreach (SaveData id in list) recipe.Passives.Add(ReadId(id));
                if (stored.GetData("legend") != null) recipe.Legend = ReadId(stored.GetData("legend"));
                if (!byInstance.TryGetValue(recipe.InstanceId, out var book) || packages.Decode(book.GetData("id")) != recipe.Basis ||
                    !byInstance.TryGetValue(recipe.MaterialInstanceId, out var material) ||
                    packages.Decode(material.GetData("id")) != recipe.Material || equipped.Contains(recipe.MaterialInstanceId)) continue;
                if (!reserved.Add(recipe.InstanceId) || !reserved.Add(recipe.MaterialInstanceId))
                    throw new InvalidDataException("A key page belongs to more than one fusion pair.");
                CoreFusionStore.Recipes.Add(recipe.InstanceId, recipe);
                pending.Add(book, recipe);
            }
            if (pending.Count > 0) pendingInventory = root.GetData("bookInventory");
        }

        // Append the dormant book before SaveManager builds its package ID table. The
        // native snapshot then includes both original instances and all four donor decks,
        // including references to Workshop pages used nowhere else in the save.
        [HarmonyPatch(typeof(BookInventoryModel), nameof(BookInventoryModel.GetSaveData))]
        private static class SaveHeldMaterials
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookInventoryModel __instance, SaveData __result)
            {
                if (!ReferenceEquals(__instance, Singleton<BookInventoryModel>.Instance)) return;
                var books = __result.GetData("bookList");
                foreach (var recipe in CoreFusionStore.Recipes.Values)
                    if (recipe.HeldMaterial != null)
                        books.AddToList(recipe.HeldMaterial.GetSaveData());
            }
        }

        // Native deserialization has counted and assigned instance IDs to both books.
        // Only the working inventory hides the material. Removing the mod leaves both
        // ordinary books in the original save, without a custom loader or item ID.
        [HarmonyPatch(typeof(BookInventoryModel), nameof(BookInventoryModel.LoadFromSaveData))]
        private static class HoldMaterialsAfterLoad
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookInventoryModel __instance, SaveData data)
            {
                if (!ReferenceEquals(data, pendingInventory)) return;
                pendingInventory = null;
                pending.Clear();
                foreach (var recipe in CoreFusionStore.Recipes.Values.ToList())
                {
                    var material = __instance.GetBookByInstanceId(recipe.MaterialInstanceId);
                    var basis = __instance.GetBookByInstanceId(recipe.InstanceId);
                    if (basis?.BookId == recipe.Basis && CoreFusionStore.HoldLoadedMaterial(__instance, recipe, material)) continue;
                    CoreFusionStore.Recipes.Remove(recipe.InstanceId);
                    if (basis?.BookId != recipe.Basis) continue;
                    foreach (SaveData row in data.GetData("bookList"))
                        if (row.GetInt("instanceId") == recipe.InstanceId)
                        {
                            basis.LoadFromSaveData(row);
                            break;
                        }
                }
            }
        }

        [HarmonyPatch(typeof(BookModel), nameof(BookModel.LoadFromSaveDataExceptId))]
        private static class RestoreDefinition
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BookModel __instance, SaveData data)
            {
                if (!pending.TryGetValue(data, out var recipe)) return;
                pending.Remove(data);
                if (__instance.ClassInfo != null && !__instance.ClassInfo.isError && __instance.BookId == recipe.Basis)
                    CoreFusionStore.ApplyDefinition(__instance, recipe);
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookModel __instance)
            {
                if (!CoreFusionStore.IsFused(__instance)) return;
                __instance.InitReservedDataForPassiveSuccession();
                CoreFusionStore.InitializePassiveReservations(__instance);
            }
        }
    }
}
