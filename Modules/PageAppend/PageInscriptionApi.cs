using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    /// <summary>Exposes player inscriptions, key-page fusions and battle-only pages to other mods.</summary>
    public static class PageInscriptionApi
    {
        internal const string TemporaryPackage = Entry.PackageId + ".temporary";
        private static readonly Dictionary<int, TemporaryPage> Temporary = new Dictionary<int, TemporaryPage>();
        private static int lastId;

        // A property allows dependants to check the actual loaded API, even with an older DLL.
        public static int Version => 1;

        /// <summary>Returns the resolved, visible player inscriptions, including currently equipped pages.
        /// Treat the returned definitions as read-only. Use CopyTemporary to borrow a page for battle.</summary>
        public static List<DiceCardXmlInfo> GetCreatedPages() => CompositionStore.GetCreatedCards();

        /// <summary>Identifies the current fusion of this inventory instance across reloads. Returns null for ordinary books.</summary>
        public static string GetKeyPageFusionId(BookModel book) => CoreFusionStore.FusionId(book);

        /// <summary>Books held as materials by active fusions. Treat them as read-only, unequippable inventory.</summary>
        public static BookModel[] GetReservedKeyPageMaterials() => CoreFusionStore.Recipes.Values
            .Select(recipe => recipe.HeldMaterial).Where(book => book != null).ToArray();

        /// <summary>Actual player participants checked by reception equipment restrictions. Multi-floor mods can extend this roster.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static IEnumerable<UnitDataModel> GetDeploymentLibrarians(StageController controller) =>
            StageDeployment.SelectedLibrarians(controller?.GetCurrentStageFloorModel()?.GetUnitBattleDataList());

        public static bool IsInscribed(LorId id) => id != null && IsInscribedPackage(id.packageId);

        internal static bool IsInscribedPackage(string package) =>
            package == Entry.PackageId || package == Entry.LegacyPackageId || package == TemporaryPackage ||
            EnemyPageCatalog.IsRecipePackage(package);

        /// <summary>Use your mod's package ID as owner. Dice are zero-based; pass -1 for both to keep the base dice.</summary>
        public static DiceCardXmlInfo CreateTemporary(string owner, DiceCardXmlInfo basis, DiceCardXmlInfo material,
            int baseDie = -1, int materialDie = -1, bool effectOnly = false)
        {
            CheckOwner(owner);
            var id = new LorId(TemporaryPackage, checked(lastId + 1));
            var page = ComposeEnemyPage(id, basis, material, baseDie, materialDie, effectOnly);
            lastId = id.id;
            Register(owner, page);
            return page;
        }

        internal static DiceCardXmlInfo ComposeEnemyPage(LorId id, DiceCardXmlInfo basis, DiceCardXmlInfo material,
            int baseDie, int materialDie, bool effectOnly)
        {
            if (basis == null || material == null || basis.isError || material.isError || basis.Spec == null ||
                material.Spec == null || IsInscribed(basis.id) || IsInscribed(material.id) ||
                CompositionStore.RequiresForbiddenMode(basis, material))
                throw new ArgumentException("Expected ordinary source pages and a material costing no more than the base.");
            if (baseDie != -1 || materialDie != -1 || effectOnly)
            {
                if (baseDie < 0 || baseDie >= basis.DiceBehaviourList.Count)
                    throw new ArgumentOutOfRangeException(nameof(baseDie));
                if (materialDie < 0 || materialDie >= material.DiceBehaviourList.Count)
                    throw new ArgumentOutOfRangeException(nameof(materialDie));
                if (effectOnly && string.IsNullOrEmpty(material.DiceBehaviourList[materialDie].Script))
                    throw new ArgumentException("The selected material die has no ability.", nameof(materialDie));
            }
            var page = Effects.Compose(basis, material, id, baseDie, materialDie, effectOnly);
            page.workshopName = basis.Name + " + " + material.Name;
            MarkEnemyOnly(page);
            return page;
        }

        /// <summary>Creates a deep battle copy of an existing player inscription, retaining its name, artwork and effects.</summary>
        public static DiceCardXmlInfo CopyTemporary(string owner, DiceCardXmlInfo source)
        {
            CheckOwner(owner);
            if (source == null || !CompositionStore.IsRegistered(source))
                throw new ArgumentException("Expected an active player inscription.", nameof(source));
            var page = Effects.CopyInscription(source);
            page.workshopID = TemporaryPackage;
            page._id = checked(++lastId);
            Register(owner, page);
            return page;
        }

        // A shared player recipe can use historical nested inscriptions and forbidden materials.
        // Keep its ID and lifetime in the battle-only registry, even for hidden legacy sources.
        internal static DiceCardXmlInfo RestoreTemporary(string owner, DiceCardXmlInfo basis, DiceCardXmlInfo material,
            int baseDie, int materialDie, bool append, bool? forbidden, string name, int? temporaryId, int? nameSlot)
        {
            CheckOwner(owner);
            // RuinaDuel needs matching IDs on both clients before Compose derives choice faces.
            var id = new LorId(TemporaryPackage, temporaryId ?? checked(++lastId));
            var page = Effects.Compose(basis, material, id, baseDie, materialDie, append);
            Effects.SetForbidden(page, forbidden ?? CompositionStore.RequiresForbiddenMode(basis, material));
            if (!string.IsNullOrEmpty(name)) page.workshopName = name;
            else if (nameSlot.HasValue) page.workshopName = Effects.AutomaticName(basis, nameSlot.Value);
            Register(owner, page);
            return page;
        }

        /// <summary>Release these pages after the battle or wave has finished using them.</summary>
        public static void ReleaseTemporary(string owner, IEnumerable<DiceCardXmlInfo> pages)
        {
            CheckOwner(owner);
            if (pages == null) return;
            foreach (var page in pages)
            {
                TemporaryPage entry;
                if (page != null && page.workshopID == TemporaryPackage && Temporary.TryGetValue(page._id, out entry) &&
                    entry.Owner == owner && ReferenceEquals(entry.Page, page)) Temporary.Remove(page._id);
            }
        }

        /// <summary>Releases every outstanding temporary page created by this owner.</summary>
        public static void ClearTemporary(string owner)
        {
            CheckOwner(owner);
            foreach (int id in Temporary.Where(pair => pair.Value.Owner == owner).Select(pair => pair.Key).ToList())
                Temporary.Remove(id);
        }

        private static void CheckOwner(string owner)
        {
            if (string.IsNullOrWhiteSpace(owner)) throw new ArgumentException("Expected the caller's package ID.", nameof(owner));
        }

        private static void Register(string owner, DiceCardXmlInfo page)
        {
            MarkEnemyOnly(page);
            Temporary.Add(page._id, new TemporaryPage { Owner = owner, Page = page });
        }

        private static void MarkEnemyOnly(DiceCardXmlInfo page)
        {
            if (!page.optionList.Contains(CardOption.NoInventory)) page.optionList.Add(CardOption.NoInventory);
        }

        private sealed class TemporaryPage
        {
            internal string Owner;
            internal DiceCardXmlInfo Page;
        }

        // Both kinds resolve through the standard card lookup used by DeckModel.SetDeck.
        // They stay outside the iterable native inventory/reward catalog.
        [HarmonyPatch(typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool))]
        private static class LookupEnemyPage
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(LorId id, ref DiceCardXmlInfo __result)
            {
                if (EnemyPageCatalog.IsRecipePackage(id?.packageId) && EnemyPageCatalog.TryGet(id, out var page))
                {
                    __result = page;
                    return false;
                }
                TemporaryPage entry;
                if (id?.packageId != TemporaryPackage || !Temporary.TryGetValue(id.id, out entry)) return true;
                __result = entry.Page;
                return false;
            }
        }
    }
}
