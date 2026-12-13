using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BEPFTU.Base;
using GameSave;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    internal sealed class SparringPageProvider : SparringPages
    {
        internal override SaveData ExportRecipes() => CompositionStore.ExportRecipes();
        internal override DiceCardXmlInfo[] Sources(DiceCardXmlInfo page) => Effects.Sources(page);
        internal override DiceCardXmlInfo Compose(string owner, DiceCardXmlInfo basis, DiceCardXmlInfo material,
            int baseDie, int materialDie, bool append, bool? forbidden, string name, int? temporaryId, int? nameSlot) =>
            PageInscriptionApi.RestoreTemporary(owner, basis, material, baseDie, materialDie, append, forbidden, name,
                temporaryId, nameSlot);
        internal override void ClearTemporary(string owner) => PageInscriptionApi.ClearTemporary(owner);
        internal override BookXmlInfo OriginalBook(BookXmlInfo book) => CoreFusionStore.OriginalBook(book);

        internal override SparringFusion GetFusion(BookModel book)
        {
            var recipe = CoreFusionStore.AppliedRecipe(book);
            if (recipe == null) return null;
            var legend = CompositionStore.ResolveLegacySource(recipe.Legend);
            if (!recipe.Legend.IsNone() && !CoreFusionLore.CanUse(legend))
                throw new InvalidDataException("Missing key page legacy: " + recipe.Legend);
            return new SparringFusion
            {
                Material = recipe.Material, Name = recipe.Name, Forbidden = recipe.Forbidden, Hp = recipe.Hp,
                Break = book.Break, Resistance = recipe.Resistance, ResistValue = recipe.ResistValue,
                Passives = recipe.Passives.ToList(), Legend = legend
            };
        }

        internal override void ApplyFusion(BookModel book, SparringFusion fusion)
        {
            var material = Singleton<BookXmlList>.Instance.GetData(fusion.Material);
            if (material == null || material.isError || material.id != fusion.Material)
                throw new InvalidDataException("Missing fusion material: " + fusion.Material);
            if (fusion.Hp <= 0 || fusion.Break < 0 || fusion.Resistance < -1 || fusion.Resistance > 5 ||
                !Enum.IsDefined(typeof(AtkResist), fusion.ResistValue))
                throw new InvalidDataException("Invalid key page fusion stats: " + book.BookId);
            var legend = fusion.Legend;
            if (legend != null && (!CoreFusionLore.CanUse(legend) || (PageInscriptionApi.IsInscribed(legend.id) &&
                (!fusion.Forbidden || legend.id.packageId != PageInscriptionApi.TemporaryPackage))))
                throw new InvalidDataException("Invalid key page legacy: " + legend.id);
            var candidates = CoreFusionStore.Passives(book, new BookModel(material)).ToDictionary(p => p.id);
            if (fusion.Passives.Distinct().Count() != fusion.Passives.Count || fusion.Passives.Any(id => !candidates.ContainsKey(id)) ||
                (!fusion.Forbidden && fusion.Passives.Sum(id => (long)CoreFusionStore.PassiveCost(candidates[id])) +
                    CoreFusionLore.Cost(legend) > CoreFusionStore.CostLimit))
                throw new InvalidDataException("Invalid key page fusion passives: " + book.BookId);

            // ApplyDefinition clones the XML and binds the recipe to that clone. No inventory
            // recipe, reserved material, or owned passive assignment is created in the host save.
            CoreFusionStore.ApplyDefinition(book, new CoreFusionRecipe
            {
                InstanceId = book.instanceId, Basis = book.BookId, Material = fusion.Material,
                Name = fusion.Name, Forbidden = fusion.Forbidden, Hp = fusion.Hp, Break = fusion.Break,
                Resistance = fusion.Resistance, ResistValue = fusion.ResistValue,
                Passives = fusion.Passives, Legend = legend?.id ?? LorId.None
            }, detached: true);
        }

        internal override IEnumerable<(BookModel Book, List<PassiveXmlInfo> Skills)> GetDonors(BookModel book) =>
            ExtendedAttribution.SparringDonors(book);

        internal override void CopyExtra(BookModel source, BookModel destination) =>
            ExtendedAttribution.SetDetached(destination, ExtendedAttribution.GetPassives(source));

        internal override void ApplyExtra(BookModel book, List<(BookModel Book, List<PassiveXmlInfo> Skills)> donors)
        {
            if (donors.Count > AttributionDraft.DonorLimit) throw new InvalidDataException("Too many attribution donors.");
            var current = book.GetPassiveModelList().Select(slot => slot.originData?.currentpassive).ToList();
            var extra = new List<PassiveXmlInfo>();
            foreach (var donor in donors)
            foreach (var skill in donor.Skills)
            {
                if (!AttributionDraft.CanTransfer(skill) || !donor.Book.ClassInfo.EquipEffect.PassiveList.Contains(skill.id) ||
                    current.Concat(extra).Any(other => AttributionDraft.Conflicts(other, skill)))
                    throw new InvalidDataException("Invalid extended passive: " + skill?.id);
                extra.Add(skill);
            }
            if (extra.Sum(p => (long)p.cost) > AttributionDraft.CostLimit)
                throw new InvalidDataException("Extended attribution cost exceeds " + AttributionDraft.CostLimit);
            ExtendedAttribution.SetDetached(book, extra);
        }

        internal override IEnumerable<FieldInfo> TrialFields(bool hasInscription)
        {
            // A key page's legacy can affect every card, even in a deck with no inscriptions.
            // The worker copies weak entries only for objects reachable from this battle.
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            foreach (var type in new[] { typeof(Effects), typeof(CoreLoreBattle), typeof(CoreFusionLore),
                typeof(CoreFusionStore), typeof(ExtendedAttribution), typeof(ExtendedAttributionBattle) })
                foreach (var field in type.GetFields(flags))
                    if (field.FieldType.IsGenericType && field.FieldType.GetGenericTypeDefinition() == typeof(ConditionalWeakTable<,>))
                        yield return field;
            yield return typeof(PageInscriptionApi).GetField("Temporary", flags);
            if (hasInscription || CoreFusionStore.Recipes.Values.Any(r => r.Legend?.packageId == Entry.PackageId))
            {
                yield return typeof(CompositionStore).GetField("Registered", flags);
                yield return typeof(CompositionStore).GetField("Recipes", flags);
            }
        }
    }

    internal static partial class CoreFusionStore
    {
        internal static CoreFusionRecipe AppliedRecipe(BookModel book) =>
            AppliedRecipes.TryGetValue(book.ClassInfo, out var recipe) ? recipe : null;
    }

    internal static partial class ExtendedAttribution
    {
        private static readonly ConditionalWeakTable<BookModel, List<PassiveXmlInfo>> Detached =
            new ConditionalWeakTable<BookModel, List<PassiveXmlInfo>>();

        internal static IEnumerable<(BookModel Book, List<PassiveXmlInfo> Skills)> SparringDonors(BookModel book)
        {
            if (Assigned.TryGetValue(book, out var draft))
                foreach (var donor in draft.Donors) yield return (donor, draft.GetPassives(donor));
        }

        internal static void SetDetached(BookModel book, List<PassiveXmlInfo> passives)
        {
            Detached.Remove(book);
            if (passives.Count > 0) Detached.Add(book, passives);
        }

        internal static bool TryGetDetached(BookModel book, out List<PassiveXmlInfo> passives)
        {
            passives = null;
            if (book == null || !Detached.TryGetValue(book, out var list)) return false;
            // The enemy initializer filters duplicate native abilities in place.
            passives = new List<PassiveXmlInfo>(list);
            return true;
        }
    }
}
