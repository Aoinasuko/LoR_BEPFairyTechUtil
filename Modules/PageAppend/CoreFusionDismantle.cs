using System;
using System.Collections.Generic;
using System.Linq;
using BEPFTU.Base;

namespace BEPPageAppend
{
    internal static partial class CoreFusionStore
    {
        internal static bool HasFusionRecipe(BookModel book) => book?.ClassInfo != null &&
            Recipes.TryGetValue(book.instanceId, out var recipe) && book.BookId == recipe.Basis;

        // Keep the native ownership count and the actual book, including every deck.
        // Only remove it from the list used for equipping, feeding and attribution.
        internal static bool HoldLoadedMaterial(BookInventoryModel inventory, CoreFusionRecipe recipe, BookModel material)
        {
            if (recipe == null || material?.ClassInfo == null || material.ClassInfo.isError ||
                recipe.HeldMaterial != null || material.instanceId != recipe.MaterialInstanceId ||
                material.instanceId == recipe.InstanceId || material.BookId != recipe.Material ||
                material.owner != null || material.basicBookOwner != null || !Unattributed(material.originData) ||
                !Unattributed(material.reservedData) || ExtendedAttribution.Recipient(material) != null ||
                ExtendedAttribution.AssignedTo(material) || inventory.GetBookByInstanceId(material.instanceId) != material)
                return false;
            if (!((List<BookModel>)BookList.GetValue(inventory)).Remove(material)) return false;
            recipe.HeldMaterial = material;
            return true;
        }

        internal static bool CanDismantle(BookModel book) => DismantleError(book) == null;

        internal static string DismantleError(BookModel book)
        {
            if (CompositionPersistence.StorageWarning != null) return CompositionPersistence.StorageWarning;
            var inventory = Singleton<BookInventoryModel>.Instance;
            if (book?.ClassInfo == null || book.ClassInfo.isError || inventory.GetBookByInstanceId(book.instanceId) != book ||
                !Recipes.TryGetValue(book.instanceId, out var recipe) || book.BookId != recipe.Basis ||
                !OriginalDefinitions.TryGetValue(book.ClassInfo, out _))
                return L10n.Get("FusionCannotDismantle");
            var material = recipe.HeldMaterial;
            if (material?.ClassInfo == null || material.ClassInfo.isError || material.instanceId != recipe.MaterialInstanceId ||
                material.BookId != recipe.Material || inventory.GetBookByInstanceId(material.instanceId) != null)
                return L10n.Get("FusionMissingMaterial");
            if (book.owner != null || book.basicBookOwner != null || material.owner != null || material.basicBookOwner != null)
                return L10n.Get("FusionEquipped");
            if (HasAttribution(book) || HasAttribution(material) || inventory.GetBookListAll().Any(other =>
                other != null && (LinksTo(other.originData, book, material) || LinksTo(other.reservedData, book, material))))
                return L10n.Get("FusionAttributed");
            return null;
        }

        private static bool HasAttribution(BookModel book) =>
            !Unattributed(book.originData) || !Unattributed(book.reservedData) ||
            ExtendedAttribution.Recipient(book) != null || ExtendedAttribution.AssignedTo(book);

        private static bool LinksTo(BookModel.BookEquipedBookSavedData links, BookModel basis, BookModel material) =>
            links != null && (links.equipedPassiveBookInstanceId == basis.instanceId ||
                links.equipedPassiveBookInstanceId == material.instanceId ||
                links.equipedBookIdListInPassive.Contains(basis.instanceId) ||
                links.equipedBookIdListInPassive.Contains(material.instanceId));

        internal static bool TryDismantle(BookModel book, out string error, Func<bool> save = null)
        {
            error = DismantleError(book);
            if (error != null) return false;
            var inventory = Singleton<BookInventoryModel>.Instance;
            var recipe = Recipes[book.instanceId];
            var material = recipe.HeldMaterial;
            var undo = new FusionSnapshot(book, material, recipe.Resistance,
                recipe.BasisState != FusionSource.Present || recipe.MaterialState != FusionSource.Present);
            Action restorePruned = null;
            try
            {
                if (!OriginalDefinitions.TryGetValue(book.ClassInfo, out var original))
                    throw new InvalidOperationException(L10n.Get("FusionCannotDismantle"));
                if (recipe.BasisState != FusionSource.Present) undo.Discard(book);
                else
                {
                    // Broken fusions loaded with neutral stats, skin and card restrictions.
                    // Reinitialize the entire book while keeping its identity and decks.
                    if (PageProtection.IsBroken(book.ClassInfo)) SetXmlInfo(book, original);
                    else Definition.SetValue(book, original);
                    if (!PageProtection.IsBroken(original))
                    {
                        book.SetHp(recipe.OriginalHp);
                        if (recipe.Forbidden) book.SetBp(recipe.OriginalBreak);
                        if (recipe.Resistance >= 0) SetResistance(book, recipe.Resistance, recipe.OriginalResistance);
                    }
                    RestoreInnatePassives(book);
                }
                // The donor was hidden during load. Its deserialized passive rows
                // still lack the reserved data read by isExistGivePassive().
                ((List<BookModel>)BookList.GetValue(inventory)).Add(material);
                if (recipe.MaterialState == FusionSource.Present) InitializePassiveReservations(material);
                else undo.Discard(material);
                Recipes.Remove(book.instanceId);
                restorePruned = CompositionStore.PruneHidden();
                if (!(save ?? CompositionStore.SaveGame)())
                    throw new InvalidOperationException(L10n.Get("CoreSaveFailed"));
                recipe.HeldMaterial = null;
                return true;
            }
            catch (Exception ex)
            {
                Recipes[book.instanceId] = recipe;
                restorePruned?.Invoke();
                undo.Restore(book, material);
                using (var report = CreationDiagnostic.Begin("core-dismantle"))
                {
                    report.Stage("rollback");
                    report.Detail("core.instance", recipe.InstanceId);
                    report.Detail("core.materialInstance", recipe.MaterialInstanceId);
                    report.Report("Key page dismantling cancelled; fusion restored", ex);
                }
                error = L10n.Format("FusionDismantleCancelled", ex.Message);
                return false;
            }
        }
    }
}
