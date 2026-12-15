using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPPageAppend
{
    internal enum DiceEdit { None, Replace, Append }

    internal sealed class CreatedPage
    {
        internal int Slot, Stock;
        internal string Name;
        internal DiceCardXmlInfo Card;
        internal LorId Basis, Material;
    }

    internal static class CompositionStore
    {
        internal const int Limit = 100;
        private static readonly SortedDictionary<int, Recipe> Recipes = new SortedDictionary<int, Recipe>();
        private static readonly Dictionary<LorId, DiceCardXmlInfo> Registered = new Dictionary<LorId, DiceCardXmlInfo>();
        private static readonly FieldInfo CardTable = AccessTools.Field(typeof(ItemXmlDataList), "_cardInfoTable");
        private static int lastId;
        internal static int ActiveSlot = 1;

        internal static int Count { get { return Recipes.Values.Count(recipe => !recipe.Hidden); } }
        internal static bool HasHistory { get { return lastId > 0; } }
        internal static bool StoryCleared => LibraryModel.Instance.PlayHistory.Clear_EndcontentsAllStage == 1;

        internal static List<DiceCardXmlInfo> GetCreatedCards() =>
            Registered.Values.OrderBy(page => page._id).ToList();

        internal static bool IsRegistered(DiceCardXmlInfo page)
        {
            DiceCardXmlInfo known;
            return Registered.TryGetValue(page.id, out known) && ReferenceEquals(known, page);
        }

        internal static bool TryGetRegistered(LorId id, out DiceCardXmlInfo page) => Registered.TryGetValue(id, out page);

        // A deleted player page stays private to the recipes and key pages that still use it.
        internal static DiceCardXmlInfo ResolveLegacySource(LorId id)
        {
            if (id == null || id.IsNone()) return null;
            if (id.packageId != Entry.PackageId) return ItemXmlDataList.instance.GetCardItem(id, true);
            if (!Recipes.TryGetValue(id.id, out var recipe)) return null;
            if (recipe.Hidden) return recipe.HiddenDefinition;
            return Registered.TryGetValue(id, out var card) ? card : null;
        }

        internal static bool IsForbidden(DiceCardXmlInfo page) => Effects.IsForbidden(page) ||
            (page != null && page.workshopID == Entry.PackageId && Registered.TryGetValue(page.id, out var original) &&
             Effects.IsForbidden(original));

        internal static int NextId => FindNextId(null);

        internal static int FindNextId(CreationDiagnostic attempt)
        {
            attempt?.Stage("read-stock-for-id", typeof(CreatedPageInventory), nameof(CreatedPageInventory.Stock));
            var stock = CreatedPageInventory.Stock(Singleton<InventoryModel>.Instance);
            var catalog = ItemXmlDataList.instance;
            var table = NativeCardTable(catalog);
            attempt?.Stage("allocate-page-id", typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool));
            int candidate = lastId;
            while (candidate < int.MaxValue)
            {
                var id = new LorId(Entry.PackageId, ++candidate);
                attempt?.Detail("id.candidate", id);
                if (table.ContainsKey(id) || (stock != null && stock.Exists(item => item.GetID() == id))) continue;
                var visible = catalog.GetCardItem(id, true);
                if (visible != null && !visible.isError) continue;
                if (!table.TryGetValue(id, out var probeEntry)) return candidate;
                // This key was empty immediately before our probe. A mod can cache the
                // game's missing-page sentinel even when errNull=true. Undo that side effect.
                if (IsLookupOnlyPlaceholder(catalog, id, probeEntry))
                {
                    table.Remove(id);
                    return candidate;
                }
            }
            return 0;
        }

        internal static List<CreatedPage> GetCreated()
        {
            var entries = new List<CreatedPage>();
            var stock = CreatedPageInventory.Stock(Singleton<InventoryModel>.Instance);
            foreach (var recipe in Recipes.Values)
            {
                if (recipe.Hidden) continue;
                DiceCardXmlInfo card;
                Registered.TryGetValue(recipe.Id, out card);
                entries.Add(new CreatedPage
                {
                    Slot = recipe.Slot, Card = card, Basis = recipe.Basis, Material = recipe.Material,
                    Name = card?.Name ?? recipe.Name ?? L10n.Format("CoreUnnamedPage", recipe.Slot),
                    Stock = card == null ? 0 : CreatedPageInventory.Count(stock, recipe.Id)
                });
            }
            return entries;
        }

        internal static void RefreshAutomaticNames()
        {
            foreach (var recipe in Recipes.Values)
            {
                if (recipe.Name != null) continue;
                var page = ResolveLegacySource(recipe.Id);
                if (page != null) page.workshopName = Effects.AutomaticName(page, recipe.Slot);
            }
        }

        internal static List<DiceCardItemModel> GetAvailable()
        {
            var inventory = Singleton<InventoryModel>.Instance.GetCardListOrigin();
            return inventory == null ? new List<DiceCardItemModel>() :
                inventory.FindAll(item => item.num > 0 && IsIngredient(item.ClassInfo));
        }

        private static bool IsIngredient(DiceCardXmlInfo info) => IngredientIssue(info) == null;

        private static string IngredientIssue(DiceCardXmlInfo info)
        {
            // Basic cards are infinite virtual entries. NoInventory pages never enter the stock.
            if (info == null) return "Page definition missing";
            if (PageInscriptionApi.IsInscribed(info.id)) return "Already inscribed";
            if (info.isError || BEPFTU.Base.PageProtection.IsBlank(info)) return "Placeholder page";
            if (info.Spec == null) return "Missing page specification";
            if (info.optionList == null) return "Missing page options";
            if (info.optionList.Contains(CardOption.Basic)) return "Infinite basic page";
            if (info.optionList.Contains(CardOption.NoInventory)) return "NoInventory page";
            return null;
        }

        internal static bool RequiresForbiddenMode(DiceCardXmlInfo basis, DiceCardXmlInfo material) =>
            material.Spec.Cost > basis.Spec.Cost;

        internal static bool IsMaterial(DiceCardXmlInfo basis, DiceCardXmlInfo material, bool allowForbidden = false) =>
            PairIssue(basis, material, allowForbidden && StoryCleared, null) == null;

        private static string PairIssue(DiceCardXmlInfo basis, DiceCardXmlInfo material, bool permitOverCost, CreationDiagnostic attempt)
        {
            attempt?.Stage("validate-ingredients");
            var issue = IngredientIssue(basis);
            if (issue != null) return "Base: " + issue;
            issue = IngredientIssue(material);
            if (issue != null) return "Material: " + issue;

            attempt?.Stage("validate-cost");
            if (RequiresForbiddenMode(basis, material) && !permitOverCost)
                return "Material costs more than the base and Forbidden Pages are not enabled";

            attempt?.Stage("validate-stock", typeof(InventoryModel), nameof(InventoryModel.GetCardCount), typeof(LorId));
            var inventory = Singleton<InventoryModel>.Instance;
            var basisCount = inventory.GetCardCount(basis.id);
            attempt?.Detail("stock.base", basisCount);
            if (basisCount <= 0) return "No unequipped copy of the base";
            var required = basis.id == material.id ? 2 : 1;
            var available = inventory.GetCardCount(material.id);
            attempt?.Detail("stock.material.required", required);
            attempt?.Detail("stock.material", available);
            return available < required ? "Insufficient unequipped copies of the material" : null;
        }

        private static string EditIssue(DiceCardXmlInfo basis, DiceCardXmlInfo material, DiceEdit mode, int baseDie, int materialDie)
        {
            if (mode == DiceEdit.None) return null;
            if (mode != DiceEdit.Append && mode != DiceEdit.Replace) return "Unknown dice edit mode";
            if (basis.DiceBehaviourList == null || baseDie < 0 || baseDie >= basis.DiceBehaviourList.Count ||
                basis.DiceBehaviourList[baseDie] == null) return "Selected base die is missing";
            if (material.DiceBehaviourList == null || materialDie < 0 || materialDie >= material.DiceBehaviourList.Count ||
                material.DiceBehaviourList[materialDie] == null) return "Selected material die is missing";
            if (mode == DiceEdit.Append && string.IsNullOrEmpty(material.DiceBehaviourList[materialDie].Script))
                return "Selected material die has no ability to append";
            return null;
        }

        internal static bool TryCreate(DiceCardXmlInfo basis, DiceCardXmlInfo material, DiceEdit mode,
            int baseDie, int materialDie, out DiceCardXmlInfo result, out string error)
        {
            return TryCreateNamed(basis, material, mode, baseDie, materialDie, null, out result, out error);
        }

        internal static bool TryCreateNamed(DiceCardXmlInfo basis, DiceCardXmlInfo material, DiceEdit mode,
            int baseDie, int materialDie, string name, out DiceCardXmlInfo result, out string error, bool allowForbidden = false)
        {
            result = null;
            using (var attempt = CreationDiagnostic.Begin("create", basis, material, mode, baseDie, materialDie))
            {
                var previousId = lastId;
                Recipe addedRecipe = null;
                DiceCardXmlInfo created = null;
                try
                {
                    attempt.Stage("check-storage");
                    if (CompositionPersistence.StorageWarning != null)
                        return Reject(attempt, CompositionPersistence.StorageWarning, out error);
                    attempt.Stage("check-recipe-limit");
                    if (Count >= Limit) return Reject(attempt, L10n.Format("CoreLimitReached", Limit), out error);
                    attempt.Stage("validate-name");
                    name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
                    if (name != null)
                    {
                        try { XmlConvert.VerifyXmlChars(name); }
                        catch (XmlException invalid)
                        {
                            error = L10n.Get("CoreInvalidName");
                            attempt.Report(error, invalid);
                            return false;
                        }
                    }

                    var catalog = ItemXmlDataList.instance;
                    bool permitOverCost = allowForbidden && StoryCleared;
                    attempt.Detail("forbidden.permitted", permitOverCost);
                    attempt.Stage("resolve-base", typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool));
                    basis = basis == null ? null : catalog.GetCardItem(basis.id, true);
                    if (basis == null) return RejectPair(attempt, "Base definition missing from catalog", permitOverCost, out error);
                    attempt.Stage("resolve-material", typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool));
                    material = material == null ? null : catalog.GetCardItem(material.id, true);
                    if (material == null) return RejectPair(attempt, "Material definition missing from catalog", permitOverCost, out error);
                    attempt.Sources(basis, material, mode, baseDie, materialDie);
                    var pairIssue = PairIssue(basis, material, permitOverCost, attempt);
                    if (pairIssue != null) return RejectPair(attempt, pairIssue, permitOverCost, out error);
                    attempt.Stage("validate-dice");
                    var editIssue = EditIssue(basis, material, mode, baseDie, materialDie);
                    if (editIssue != null) return Reject(attempt, L10n.Get("CoreInvalidDice"), out error, editIssue);

                    int slot = FindNextId(attempt);
                    if (slot == 0) return Reject(attempt, L10n.Get("CoreNoFreeId"), out error);
                    var recipe = new Recipe(slot, basis.id, material.id, mode, baseDie, materialDie, name);
                    attempt.Detail("result", recipe.Id);
                    attempt.Stage("compose-page", typeof(Effects), nameof(Effects.Compose));
                    created = recipe.Build(basis, material);
                    Register(created, attempt);
                    attempt.Stage("register-recipe");
                    Recipes.Add(slot, recipe);
                    addedRecipe = recipe;
                    lastId = slot;
                    var ingredients = new Dictionary<LorId, int> { [basis.id] = 1 };
                    ingredients[material.id] = basis.id == material.id ? 2 : 1;
                    ConsumeAndSave(ingredients, created.id, SaveGame, attempt);
                    result = created;
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    if (created != null)
                    {
                        try
                        {
                            Unregister(created);
                            attempt.Detail("rollback.catalog", "removed partial registration");
                        }
                        catch (Exception cleanup) { attempt.RollbackError("unregister-page", cleanup); }
                    }
                    if (addedRecipe != null)
                    {
                        Recipes.Remove(addedRecipe.Slot);
                        lastId = previousId;
                        attempt.Detail("rollback.recipe", "removed and restored ID counter");
                    }
                    attempt.Report("Page creation failed", ex);
                    error = L10n.Format("CoreCreateCancelled", ex.Message);
                    return false;
                }
            }
        }

        private static bool RejectPair(CreationDiagnostic attempt, string reason, bool permitOverCost, out string error) =>
            Reject(attempt, L10n.Get(permitOverCost ? "CoreInvalidPairUnlocked" : "CoreInvalidPair"), out error, reason);

        private static bool Reject(CreationDiagnostic attempt, string message, out string error, string reason = null)
        {
            error = message;
            attempt.Report(reason ?? message);
            return false;
        }

        // Historic saves can refer to an earlier inscription. Expand those recipes once
        // in reverse dependency order, charging only the original, unequipped pages.
        internal static Dictionary<LorId, int> CopyIngredients(int slot) => ResolveCopyIngredients(slot, null);

        private static Dictionary<LorId, int> ResolveCopyIngredients(int slot, CreationDiagnostic attempt)
        {
            attempt?.Stage("resolve-duplicate-recipe");
            if (!Recipes.TryGetValue(slot, out var selected)) return null;
            attempt?.Detail("recipe.base", selected.Basis);
            attempt?.Detail("recipe.material", selected.Material);
            attempt?.Detail("recipe.mode", selected.Mode);
            attempt?.Detail("recipe.baseDieIndex", selected.BaseDie);
            attempt?.Detail("recipe.materialDieIndex", selected.MaterialDie);
            DiceCardXmlInfo basis = null, material = null;
            if (attempt != null)
            {
                // Older recipes may have a previously created page as a direct ingredient.
                Registered.TryGetValue(selected.Basis, out basis);
                Registered.TryGetValue(selected.Material, out material);
                attempt.Sources(basis, material, selected.Mode, selected.BaseDie, selected.MaterialDie);
            }
            if (selected.Hidden || !Registered.ContainsKey(selected.Id))
            {
                attempt?.Detail("recipe.unavailable", selected.Hidden ? "hidden" : "definition not registered");
                return null;
            }
            attempt?.Stage("expand-original-ingredients");
            var counts = new Dictionary<LorId, int> { [selected.Id] = 1 };
            foreach (var recipe in Recipes.Values.Reverse())
            {
                if (!counts.TryGetValue(recipe.Id, out var quantity)) continue;
                counts.Remove(recipe.Id);
                foreach (var id in new[] { recipe.Basis, recipe.Material })
                {
                    if (id.packageId == Entry.PackageId && id.id >= recipe.Slot)
                    {
                        attempt?.Detail("invalid.ancestor", id);
                        return null;
                    }
                    counts.TryGetValue(id, out var other);
                    if (other > int.MaxValue - quantity)
                    {
                        attempt?.Detail("ingredient.countOverflow", id);
                        return null;
                    }
                    counts[id] = other + quantity;
                }
            }
            attempt?.Stage("resolve-original-ingredients", typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool));
            foreach (var id in counts.Keys)
            {
                attempt?.Detail("ingredient", id);
                var page = ItemXmlDataList.instance.GetCardItem(id, true);
                if (attempt != null)
                {
                    if (id == selected.Basis) basis = page;
                    if (id == selected.Material) material = page;
                    attempt.Sources(basis, material, selected.Mode, selected.BaseDie, selected.MaterialDie);
                }
                var issue = IngredientIssue(page);
                if (issue != null)
                {
                    attempt?.Detail("ingredient.issue", issue);
                    return null;
                }
            }
            return counts;
        }

        internal static bool TryDuplicate(int slot, out string error, Func<bool> save = null)
        {
            using (var attempt = CreationDiagnostic.Begin("duplicate"))
            {
                try
                {
                    attempt.Detail("result", new LorId(Entry.PackageId, slot));
                    attempt.Stage("check-storage");
                    if (CompositionPersistence.StorageWarning != null)
                        return Reject(attempt, CompositionPersistence.StorageWarning, out error);
                    var ingredients = ResolveCopyIngredients(slot, attempt);
                    if (ingredients == null) return Reject(attempt, L10n.Get("UiMissingSource"), out error);
                    ConsumeAndSave(ingredients, Recipes[slot].Id, save ?? SaveGame, attempt);
                    error = null;
                    return true;
                }
                catch (Exception ex)
                {
                    attempt.Report("Page duplication failed", ex);
                    error = L10n.Format("CoreCreateCancelled", ex.Message);
                    return false;
                }
            }
        }

        private static void ConsumeAndSave(Dictionary<LorId, int> ingredients, LorId result, Func<bool> save, CreationDiagnostic attempt)
        {
            attempt.Stage("read-inventory");
            var inventory = Singleton<InventoryModel>.Instance;
            var stock = CreatedPageInventory.Stock(inventory);
            var before = new CreatedPageInventory.Snapshot(stock);
            int initialResultCount = CreatedPageInventory.Count(stock, result);
            attempt.Stage("check-ingredient-stock");
            var remaining = new Dictionary<LorId, int>();
            foreach (var pair in ingredients)
            {
                attempt.Detail("ingredient", pair.Key);
                attempt.Detail("ingredient.required", pair.Value);
                int available = CreatedPageInventory.Count(stock, pair.Key);
                attempt.Detail("ingredient.available", available);
                if (available < pair.Value)
                    throw new InvalidOperationException(L10n.Get("CoreStockChanged"));
                remaining.Add(pair.Key, available - pair.Value);
            }
            try
            {
                attempt.Stage("consume-ingredient", typeof(InventoryModel), nameof(InventoryModel.RemoveCard), typeof(LorId), typeof(int));
                foreach (var pair in ingredients)
                {
                    attempt.Detail("consuming", pair.Key);
                    attempt.Detail("consuming.count", pair.Value);
                    if (!inventory.RemoveCard(pair.Key, pair.Value))
                    {
                        attempt.Detail("RemoveCard.returned", false);
                        throw new InvalidOperationException(L10n.Get("CoreStockChanged"));
                    }
                }
                foreach (var pair in remaining)
                {
                    int actual = CreatedPageInventory.Count(CreatedPageInventory.Stock(inventory), pair.Key);
                    if (actual == pair.Value) continue;
                    attempt.Stage("verify-consumed-ingredient", typeof(InventoryModel), nameof(InventoryModel.RemoveCard), typeof(LorId), typeof(int));
                    attempt.Detail("ingredient", pair.Key);
                    attempt.Detail("ingredient.expectedRemaining", pair.Value);
                    attempt.Detail("ingredient.observedRemaining", actual);
                    throw new InvalidOperationException(L10n.Get("CoreStockChanged"));
                }
                if (CreatedPageInventory.Count(CreatedPageInventory.Stock(inventory), result) != initialResultCount)
                {
                    attempt.Stage("verify-result-before-grant", typeof(InventoryModel), nameof(InventoryModel.RemoveCard), typeof(LorId), typeof(int));
                    attempt.Detail("result.issue", "Removing ingredients also changed the result stack");
                    throw new InvalidOperationException(L10n.Get("CoreStockChanged"));
                }
                CreatedPageInventory.Add(inventory, result, 1, attempt);
                attempt.Stage("save");
                if (!save())
                {
                    attempt.Detail("save.returned", false);
                    throw new InvalidOperationException(L10n.Get("CoreSaveFailed"));
                }
            }
            catch
            {
                try
                {
                    before.Restore(inventory);
                    attempt.Detail("rollback.inventory", "restored pre-craft stock");
                }
                catch (Exception cleanup) { attempt.RollbackError("restore-inventory", cleanup); }
                throw;
            }
        }

        internal static bool TryDelete(int slot, out string error) => TryDeleteWithSave(slot, out error, SaveGame);

        internal static bool TryDeleteWithSave(int slot, out string error, Func<bool> save)
        {
            if (CompositionPersistence.StorageWarning != null) { error = CompositionPersistence.StorageWarning; return false; }
            Recipe recipe;
            if (!Recipes.TryGetValue(slot, out recipe) || recipe.Hidden)
            {
                error = L10n.Get("CoreDeleteMissing");
                return false;
            }
            CompositionRemoval undo = null;
            Action restorePruned = null;
            DiceCardXmlInfo card;
            Registered.TryGetValue(recipe.Id, out card);
            try
            {
                undo = CompositionRemoval.Apply(recipe.Id);
                recipe.Hidden = true;
                recipe.HiddenDefinition = card;
                if (card != null) Unregister(card);
                restorePruned = PruneHidden();
                if (!save()) throw new InvalidOperationException(L10n.Get("CoreSaveFailed"));
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                restorePruned?.Invoke();
                recipe.Hidden = false;
                recipe.HiddenDefinition = null;
                if (card != null && !Registered.ContainsKey(recipe.Id)) Register(card);
                undo?.Rollback();
                Debug.LogError("[PageAppend] " + ex);
                error = L10n.Format("CoreDeleteCancelled", ex.Message);
                return false;
            }
        }

        // Keep legacy sources on fused key pages, along with the ancestors of older chained recipes.
        // The caller can reinstate pruned records if the accompanying save fails.
        internal static Action PruneHidden()
        {
            var removed = new List<Recipe>();
            var needed = new HashSet<int>(CoreFusionStore.Recipes.Values.Select(core => core.Legend)
                .Where(id => id?.packageId == Entry.PackageId).Select(id => id.id));
            foreach (var recipe in Recipes.Values.Reverse())
            {
                if (recipe.Hidden && !needed.Contains(recipe.Slot))
                {
                    removed.Add(recipe);
                    continue;
                }
                if (recipe.Basis.packageId == Entry.PackageId) needed.Add(recipe.Basis.id);
                if (recipe.Material.packageId == Entry.PackageId) needed.Add(recipe.Material.id);
            }
            if (removed.Count == 0) return null;
            foreach (var recipe in removed) Recipes.Remove(recipe.Slot);
            return () => { foreach (var recipe in removed) Recipes.Add(recipe.Slot, recipe); };
        }

        private static Dictionary<LorId, DiceCardXmlInfo> NativeCardTable(ItemXmlDataList catalog) =>
            (Dictionary<LorId, DiceCardXmlInfo>)CardTable.GetValue(catalog);

        private static bool IsLookupOnlyPlaceholder(ItemXmlDataList catalog, LorId id, DiceCardXmlInfo page) =>
            page != null && page.isError && page.id == id &&
            !catalog.GetCardList().Exists(p => p.id == id) &&
            !catalog.GetAllWorkshopData().Values.Any(list => list.Exists(p => p.id == id));

        private static void Register(DiceCardXmlInfo card, CreationDiagnostic attempt = null)
        {
            var catalog = ItemXmlDataList.instance;
            var id = card.id;
            var table = NativeCardTable(catalog);
            attempt?.Stage("check-generated-id", typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool));
            bool hadEntry = table.TryGetValue(id, out var previous);
            // A saved recipe has a stable ID. BaseMod may have cached a missing-page
            // sentinel before the recipe was loaded. Never reclaim a genuine definition.
            if (hadEntry && (attempt != null || id.packageId != Entry.PackageId || !Recipes.ContainsKey(id.id) ||
                !IsLookupOnlyPlaceholder(catalog, id, previous)))
                throw new InvalidOperationException(L10n.Get("CoreDuplicateId"));
            var visible = catalog.GetCardItem(id, true);
            if (visible != null && !visible.isError)
                throw new InvalidOperationException(L10n.Get("CoreDuplicateId"));
            if (table.TryGetValue(id, out var existing))
            {
                if ((hadEntry && !ReferenceEquals(previous, existing)) || !IsLookupOnlyPlaceholder(catalog, id, existing))
                    throw new InvalidOperationException(L10n.Get("CoreDuplicateId"));
                table.Remove(id);
            }
            try
            {
                var added = new List<DiceCardXmlInfo> { card };
                attempt?.Stage("register-card", typeof(ItemXmlDataList), nameof(ItemXmlDataList.AddCardInfoByMod));
                catalog.AddCardInfoByMod(Entry.PackageId, added);
                attempt?.Stage("verify-registered-card", typeof(ItemXmlDataList), nameof(ItemXmlDataList.AddCardInfoByMod));
                if (!table.TryGetValue(id, out var stored) || !ReferenceEquals(stored, card) ||
                    !ReferenceEquals(catalog.GetCardItem(id, true), card))
                {
                    attempt?.RelatedCall(typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool));
                    throw new InvalidOperationException(L10n.Get("CoreRegistrationFailed"));
                }
                attempt?.Stage("register-workshop-page", typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetAllWorkshopData));
                var workshopList = catalog.GetAllWorkshopData()[Entry.PackageId];
                if (!workshopList.Contains(card)) workshopList.Add(card);
                attempt?.Stage("register-local-page");
                Registered.Add(id, card);
            }
            catch
            {
                // New creations are rolled back by their transaction. Restoration and delete
                // rollback also use this method and must undo any partial native registration.
                if (attempt == null)
                {
                    try { Unregister(card); }
                    finally
                    {
                        if (hadEntry && !table.ContainsKey(id)) table.Add(id, previous);
                    }
                }
                throw;
            }
        }

        private static void Unregister(DiceCardXmlInfo card)
        {
            var catalog = ItemXmlDataList.instance;
            var lookup = NativeCardTable(catalog);
            DiceCardXmlInfo current;
            if (lookup != null && lookup.TryGetValue(card.id, out current) && ReferenceEquals(card, current))
                lookup.Remove(card.id);
            catalog.GetCardList()?.Remove(card);
            List<DiceCardXmlInfo> list;
            if (catalog.GetAllWorkshopData().TryGetValue(Entry.PackageId, out list)) list.Remove(card);
            if (Registered.TryGetValue(card.id, out current) && ReferenceEquals(card, current))
                Registered.Remove(card.id);
        }

        internal static SaveData ExportRecipes()
        {
            var entries = new SaveData(SaveDataType.List);
            foreach (var recipe in Recipes.Values) entries.AddToList(recipe.Encode());
            if (lastId > 0 && !Recipes.ContainsKey(lastId))
            {
                var sequence = new SaveData();
                sequence.AddData("lastId", new SaveData(lastId));
                entries.AddToList(sequence);
            }
            return entries;
        }

        internal static void Reset()
        {
            foreach (var card in Registered.Values.ToList()) Unregister(card);
            Recipes.Clear();
            lastId = 0;
            SaveProjection.Reset();
        }

        internal static void RestoreRecipes(SaveData entries)
        {
            if (entries == null) return;
            foreach (var entry in entries)
            {
                if (entry.GetData("lastId") != null)
                {
                    lastId = Math.Max(lastId, entry.GetInt("lastId"));
                    continue;
                }
                var recipe = Recipe.Decode(entry);
                if (recipe.Slot < 1 || Recipes.ContainsKey(recipe.Slot)) continue;
                lastId = Math.Max(lastId, recipe.Slot);
                Recipes.Add(recipe.Slot, recipe);
            }
            var built = new Dictionary<int, DiceCardXmlInfo>();
            foreach (var recipe in Recipes.Values)
            {
                try
                {
                    var basis = ResolveIngredient(recipe.Basis, built);
                    var material = ResolveIngredient(recipe.Material, built);
                    // A disabled source feature can leave a cached error placeholder
                    // even for errNull lookups. Keep the recipe dormant until both
                    // definitions (including consumed exploration pages) are back.
                    if (basis == null || basis.isError || material == null || material.isError ||
                        BEPFTU.Base.PageProtection.IsBlank(basis) || BEPFTU.Base.PageProtection.IsBlank(material) ||
                        EditIssue(basis, material, recipe.Mode, recipe.BaseDie, recipe.MaterialDie) != null)
                        throw new InvalidOperationException(L10n.Get("CoreSourceMissing"));
                    var card = recipe.Build(basis, material);
                    if (recipe.Hidden) recipe.HiddenDefinition = card;
                    else Register(card);
                    built.Add(recipe.Slot, card);
                }
                catch (Exception ex)
                {
                    // Retain the recipe if an ingredient's mod has temporarily been disabled.
                    Debug.LogWarning("[PageAppend] " + L10n.Format("CoreRestoreDeferred", recipe.Slot, ex));
                }
            }
        }

        private static DiceCardXmlInfo ResolveIngredient(LorId id, Dictionary<int, DiceCardXmlInfo> built)
        {
            if (id.packageId != Entry.PackageId) return ItemXmlDataList.instance.GetCardItem(id, true);
            DiceCardXmlInfo page;
            return built.TryGetValue(id.id, out page) ? page : null;
        }

        internal static List<DiceCardXmlInfo> IncludeExclusivePages(List<DiceCardXmlInfo> originals)
        {
            if (originals == null || originals.Count == 0 || Count == 0) return originals;
            List<DiceCardXmlInfo> extended = null;
            var permitted = new HashSet<LorId>(originals.Select(page => page.id));
            foreach (var recipe in Recipes.Values)
            {
                if (!permitted.Contains(recipe.Basis)) continue;
                permitted.Add(recipe.Id);
                DiceCardXmlInfo card;
                if (!recipe.Hidden && Registered.TryGetValue(recipe.Id, out card) && card.IsOnlyPage())
                {
                    if (extended == null) extended = new List<DiceCardXmlInfo>(originals);
                    extended.Add(card);
                }
            }
            return extended ?? originals;
        }

        [ThreadStatic] internal static Action<bool> ObserveSteamSave;

        internal static bool SaveGame()
        {
            // Steam reports its synchronous disk result via a callback that SaveManager discards.
            bool? returned = null, wrote = null;
            var previous = ObserveSteamSave;
            var trace = CreationSaveLog.Start();
            ObserveSteamSave = success => wrote = success;
            try
            {
                returned = Singleton<SaveManager>.Instance.SavePlayData(ActiveSlot);
                return returned.Value && wrote != false;
            }
            finally
            {
                ObserveSteamSave = previous;
                trace?.Finish(returned, wrote);
            }
        }

        private sealed class Recipe
        {
            internal readonly int Slot, BaseDie, MaterialDie;
            internal readonly LorId Basis, Material;
            internal readonly DiceEdit Mode;
            // Older saves recorded both user-entered and automatic names here. Honor every
            // saved name literally; only an absent name can safely be regenerated.
            internal readonly string Name;
            internal bool Hidden;
            internal DiceCardXmlInfo HiddenDefinition;
            private bool? forbidden;
            internal LorId Id { get { return new LorId(Entry.PackageId, Slot); } }

            internal Recipe(int slot, LorId basis, LorId material, DiceEdit mode, int baseDie, int materialDie, string name)
            {
                Slot = slot;
                Basis = basis;
                Material = material;
                Mode = mode;
                BaseDie = mode == DiceEdit.None ? -1 : baseDie;
                MaterialDie = mode == DiceEdit.None ? -1 : materialDie;
                Name = string.IsNullOrWhiteSpace(name) ? null : name;
            }

            internal DiceCardXmlInfo Build(DiceCardXmlInfo basis, DiceCardXmlInfo material)
            {
                var card = Effects.Compose(basis, material, Id, BaseDie, MaterialDie, Mode == DiceEdit.Append);
                // Imported recipes predate this flag. Evaluate those once, then keep the
                // original classification even if a source mod changes its printed costs.
                if (!forbidden.HasValue) forbidden = Effects.IsForbidden(card);
                else Effects.SetForbidden(card, forbidden.Value);
                if (Name != null) card.workshopName = Name;
                return card;
            }

            internal SaveData Encode()
            {
                var data = new SaveData();
                data.AddData("slot", new SaveData(Slot));
                data.AddData("basePid", new SaveData(Basis.packageId));
                data.AddData("baseId", new SaveData(Basis.id));
                data.AddData("materialPid", new SaveData(Material.packageId));
                data.AddData("materialId", new SaveData(Material.id));
                data.AddData("mode", new SaveData((int)Mode));
                data.AddData("baseDie", new SaveData(BaseDie));
                data.AddData("materialDie", new SaveData(MaterialDie));
                if (Name != null) data.AddData("name", new SaveData(Name));
                if (Hidden) data.AddData("hidden", new SaveData(1));
                if (forbidden.HasValue) data.AddData("forbidden", new SaveData(forbidden.Value ? 1 : 0));
                return data;
            }

            internal static Recipe Decode(SaveData data)
            {
                return new Recipe(data.GetInt("slot"), ReadId(data, "base"), ReadId(data, "material"),
                    (DiceEdit)data.GetInt("mode"), data.GetInt("baseDie"), data.GetInt("materialDie"),
                    data.GetData("name")?.GetStringSelf()) {
                        Hidden = data.GetInt("hidden") != 0, forbidden = data.GetData("forbidden") == null ?
                            (bool?)null : data.GetInt("forbidden") != 0
                    };
            }

            private static LorId ReadId(SaveData data, string source)
            {
                var package = data.GetString(source + "Pid");
                return new LorId(package == Entry.LegacyPackageId ? Entry.PackageId : package, data.GetInt(source + "Id"));
            }
        }
    }
}
