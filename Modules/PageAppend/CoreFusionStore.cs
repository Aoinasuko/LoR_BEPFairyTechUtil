using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml;
using BEPFTU.Base;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    internal static partial class ExtendedAttribution
    {
        internal static bool AssignedTo(BookModel book) => Assigned.ContainsKey(book);
    }

    // Recompute these on every load. An unavailable definition can return with its mod,
    // whereas a missing inventory row must never be recreated as a second owned copy.
    internal enum FusionSource { Present, Unavailable, MissingRow }

    internal sealed class CoreFusionRecipe
    {
        internal int InstanceId, MaterialInstanceId, Hp, OriginalHp, Break, OriginalBreak, Resistance = -1;
        internal bool Forbidden;
        internal AtkResist ResistValue, OriginalResistance;
        internal LorId Basis, Material, Legend = LorId.None;
        internal string Name;
        internal string FusionId = Guid.NewGuid().ToString("N");
        internal List<LorId> Passives = new List<LorId>();
        internal BookModel HeldMaterial;
        internal FusionSource BasisState, MaterialState;
    }

    internal static partial class CoreFusionStore
    {
        internal const int CostLimit = 30;
        internal static readonly Dictionary<int, CoreFusionRecipe> Recipes = new Dictionary<int, CoreFusionRecipe>();
        private static readonly AccessTools.FieldRef<BookModel, BookXmlInfo> Definition =
            typeof(BookModel).FieldRefAccess<BookXmlInfo>("_classInfo");
        internal static readonly Action<BookModel, BookXmlInfo> SetXmlInfo =
            AccessTools.MethodDelegate<Action<BookModel, BookXmlInfo>>(AccessTools.DeclaredMethod(typeof(BookModel), "SetXmlInfo"));
        private static readonly AccessTools.FieldRef<BookInventoryModel, List<BookModel>> BookList =
            typeof(BookInventoryModel).FieldRefAccess<List<BookModel>>("_bookList");
        private static readonly AccessTools.FieldRef<BookInventoryModel, BookCountCache> CountCache =
            typeof(BookInventoryModel).FieldRefAccess<BookCountCache>("_countCache");
        private static readonly MethodInfo Clone = typeof(object).Method("MemberwiseClone");
        private static readonly ConditionalWeakTable<BookXmlInfo, BookXmlInfo> OriginalDefinitions =
            new ConditionalWeakTable<BookXmlInfo, BookXmlInfo>();
        private static readonly ConditionalWeakTable<BookXmlInfo, CoreFusionRecipe> AppliedRecipes =
            new ConditionalWeakTable<BookXmlInfo, CoreFusionRecipe>();

        internal static bool IsFused(BookModel book) => book?.ClassInfo != null && AppliedRecipes.TryGetValue(book.ClassInfo, out _);
        internal static string FusionId(BookModel book)
        {
            if (book?.ClassInfo == null || !AppliedRecipes.TryGetValue(book.ClassInfo, out var recipe) ||
                recipe.InstanceId != book.instanceId || !Recipes.TryGetValue(book.instanceId, out var current) ||
                !ReferenceEquals(current, recipe) || Singleton<BookInventoryModel>.Instance.GetBookByInstanceId(book.instanceId) != book)
                return null;
            return recipe.FusionId;
        }
        internal static bool IsForbidden(BookModel book) => IsForbidden(book?.ClassInfo);
        internal static bool IsForbidden(BookXmlInfo definition) =>
            definition != null && AppliedRecipes.TryGetValue(definition, out var recipe) && recipe.Forbidden;

        internal static List<BookModel> Books() =>
            Singleton<BookInventoryModel>.Instance.GetBookList_equip().Where(EligibleBook).ToList();

        private static bool EligibleBook(BookModel book) =>
            book?.ClassInfo != null && !book.ClassInfo.isError && !PageProtection.IsBroken(book.ClassInfo) && book.instanceId > 0 &&
            !Recipes.ContainsKey(book.instanceId) && !book.IsBasicBook() && !book.GetLockInventoryState() &&
            book.owner == null && book.basicBookOwner == null && !book.ClassInfo.canNotEquip &&
            Unattributed(book.originData) && Unattributed(book.reservedData) &&
            ExtendedAttribution.Recipient(book) == null && !ExtendedAttribution.AssignedTo(book);

        private static bool Unattributed(BookModel.BookEquipedBookSavedData links) =>
            links == null || (links.equipedPassiveBookInstanceId == -1 && links.equipedBookIdListInPassive.Count == 0);

        internal static List<PassiveXmlInfo> Passives(BookModel basis, BookModel material)
        {
            var result = new List<PassiveXmlInfo>();
            var ids = new HashSet<LorId>();
            foreach (var book in new[] { basis, material })
            {
                if (book == null) continue;
                foreach (var id in book.ClassInfo.EquipEffect.PassiveList)
                {
                    if (id == null || id == 9999999 || !ids.Add(id)) continue;
                    var passive = Singleton<PassiveXmlList>.Instance.GetData(id);
                    if (passive != null && !passive.isError && !passive.isLock && passive.id == id) result.Add(passive);
                }
            }
            return result;
        }

        internal static int PassiveCost(PassiveXmlInfo passive) => Math.Max(0, passive.cost);

        private static List<LorId> ResolvedInnateIds(IEnumerable<LorId> ids)
        {
            var result = new List<LorId>();
            var seen = new HashSet<LorId>();
            foreach (var id in ids)
            {
                if (id == null || id == 9999999 || !seen.Add(id)) continue;
                var passive = Singleton<PassiveXmlList>.Instance.GetData(id);
                if (passive != null && !passive.isError && passive.id == id) result.Add(id);
            }
            return result;
        }

        internal static bool MissingEffect(CoreFusionRecipe recipe)
        {
            if (ResolvedInnateIds(recipe.Passives).Count != recipe.Passives.Count) return true;
            if (recipe.Legend == null || recipe.Legend.IsNone()) return false;
            var card = CompositionStore.ResolveLegacySource(recipe.Legend);
            return !CoreFusionLore.CanUse(card) || card.id != recipe.Legend;
        }

        internal static BookXmlInfo BrokenDefinition(CoreFusionRecipe recipe, BookXmlInfo original)
        {
            var broken = PageProtection.BrokenBook(recipe.Basis, fusion: true);
            OriginalDefinitions.Add(broken, original);
            AppliedRecipes.Add(broken, recipe);
            return broken;
        }

        internal static List<DiceCardXmlInfo> Cards() => CompositionStore.GetAvailable()
            .Select(row => row.ClassInfo).Where(CoreFusionLore.CanUse).ToList();

        internal static List<DiceCardXmlInfo> LegacyMaterials(bool forbidden)
        {
            // Keyword Set filters virtual basic pages through the original Cards() hook.
            var materials = Cards();
            if (forbidden && CompositionStore.StoryCleared)
                materials.AddRange(CreatedPageInventory.OwnedInscriptions().Where(CoreFusionLore.CanUse));
            return materials;
        }

        internal static int ResultHp(BookModel basis, BookModel material, bool forbidden = false)
        {
            long bonus = forbidden ? material.HP / 2 : ((long)material.HP + material.Break) / 10;
            return (int)Math.Min(int.MaxValue, basis.HP + bonus);
        }

        internal static int ResultBreak(BookModel basis, BookModel material, bool forbidden = false) =>
            forbidden ? (int)Math.Min(int.MaxValue, (long)basis.Break + material.Break / 2) : basis.Break;

        internal static AtkResist Resistance(BookModel book, int index)
        {
            switch (index)
            {
                case 0: return book.sHpResist;
                case 1: return book.pHpResist;
                case 2: return book.hHpResist;
                case 3: return book.sBpResist;
                case 4: return book.pBpResist;
                case 5: return book.hBpResist;
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        internal static void ApplyDefinition(BookModel book, CoreFusionRecipe recipe, bool detached = false)
        {
            // BookXmlInfo.Copy() returns the shared catalogue entry. Clone both affected
            // objects, retaining the base book's extended mod fields, skin, deck and IDs.
            var source = book.ClassInfo;
            var xml = (BookXmlInfo)Clone.Invoke(source, null);
            var effect = (BookEquipEffect)Clone.Invoke(xml.EquipEffect, null);
            xml.EquipEffect = effect;
            xml.Rarity = Rarity.Unique;
            xml.Chapter = 7;
            effect.Hp = recipe.Hp;
            if (recipe.Forbidden) effect.Break = recipe.Break;
            switch (recipe.Resistance)
            {
                case -1: break;
                case 0: effect.SResist = recipe.ResistValue; break;
                case 1: effect.PResist = recipe.ResistValue; break;
                case 2: effect.HResist = recipe.ResistValue; break;
                case 3: effect.SBResist = recipe.ResistValue; break;
                case 4: effect.PBResist = recipe.ResistValue; break;
                case 5: effect.HBResist = recipe.ResistValue; break;
                default: throw new ArgumentOutOfRangeException(nameof(recipe.Resistance));
            }
            // A source mod can be disabled between saves. Keep all IDs in the recipe
            // so enabling it again recovers its passives; only install resolved rows.
            effect.PassiveList = ResolvedInnateIds(recipe.Passives);
            if (recipe.Legend != null && !recipe.Legend.IsNone() &&
                (!PageInscriptionApi.IsInscribed(recipe.Legend) || (recipe.Forbidden &&
                    recipe.Legend.packageId == (detached ? PageInscriptionApi.TemporaryPackage : Entry.PackageId))) &&
                CoreFusionLore.CanUse(CompositionStore.ResolveLegacySource(recipe.Legend)))
            {
                var legacy = CoreFusionLore.PassiveId(recipe.Legend);
                if (!effect.PassiveList.Contains(legacy)) effect.PassiveList.Add(legacy);
            }
            effect._PassiveList = effect.PassiveList.Select(id =>
                new LorIdXml(id.IsBasic() ? "@origin" : id.packageId, id.id)).ToList();
            var original = OriginalBook(source);
            // Vanilla treats this as the combined count of inherent and attribution rows.
            // Additional selected passives must not consume the basis's attribution slots.
            int originalSlots = original.SuccessionPossibleNumber;
            int free = Math.Max(0, originalSlots - ResolvedInnateIds(original.EquipEffect.PassiveList).Count);
            xml.SuccessionPossibleNumber = (int)Math.Max(originalSlots, Math.Min(int.MaxValue, (long)effect.PassiveList.Count + free));
            OriginalDefinitions.Add(xml, original);
            AppliedRecipes.Add(xml, recipe);
            Definition(book) = xml;
            book.SetHp(recipe.Hp);
            if (recipe.Forbidden) book.SetBp(recipe.Break);
            if (recipe.Resistance >= 0) SetResistance(book, recipe.Resistance, recipe.ResistValue);
        }

        internal static BookXmlInfo OriginalBook(BookXmlInfo source) =>
            OriginalDefinitions.TryGetValue(source, out var unfused) ? unfused : source;

        private static readonly BehaviourDetail[] DamageTypes =
            { BehaviourDetail.Slash, BehaviourDetail.Penetrate, BehaviourDetail.Hit };

        private static void SetResistance(BookModel book, int index, AtkResist value)
        {
            if (index < 3) book.SetResistHP(DamageTypes[index], value);
            else book.SetResistBP(DamageTypes[index - 3], value);
        }

        // Inventory awards and load cleanup count books by their original LorId.
        // Artistic rarity must not lower the limit of that group for just this copy.
        [HarmonyPatch(typeof(BookXmlInfo), nameof(BookXmlInfo.Limit), MethodType.Getter)]
        private static class FusedInventoryLimit
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookXmlInfo __instance, ref int __result)
            {
                if (OriginalDefinitions.TryGetValue(__instance, out var original))
                    __result = PageProtection.IsBroken(original) ? int.MaxValue : original.Limit;
            }
        }

        [HarmonyPatch(typeof(BookXmlInfo), nameof(BookXmlInfo.Name), MethodType.Getter)]
        private static class FusedName
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BookXmlInfo __instance, ref string __result)
            {
                if (AppliedRecipes.TryGetValue(__instance, out var recipe))
                    __result = PageProtection.IsBroken(__instance) ? __instance.InnerName :
                        string.IsNullOrWhiteSpace(recipe.Name) ? L10n.Format("FusionResultName", __result) : recipe.Name;
            }
        }

        internal static bool TryCreate(BookModel basis, BookModel material, int resistance,
            IEnumerable<LorId> passives, DiceCardXmlInfo legend, out string error, Func<bool> save = null)
            => TryCreateNamed(basis, material, resistance, passives, legend, null, out error, save);

        internal static bool TryCreateNamed(BookModel basis, BookModel material, int resistance,
            IEnumerable<LorId> passives, DiceCardXmlInfo legend, string name, out string error, Func<bool> save = null)
            => TryCreateNamed(basis, material, resistance, passives, legend, name, false, out error, save);

        internal static bool TryCreateNamed(BookModel basis, BookModel material, int resistance,
            IEnumerable<LorId> passives, DiceCardXmlInfo legend, string name, bool forbidden, out string error, Func<bool> save = null)
        {
            error = CompositionPersistence.StorageWarning;
            if (error != null) return false;
            if (forbidden && !CompositionStore.StoryCleared) return Fail("CoreForbiddenLocked", out error);
            name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
            if (name != null)
            {
                try { XmlConvert.VerifyXmlChars(name); }
                catch (XmlException) { return Fail("CoreInvalidName", out error); }
            }
            var library = Singleton<BookInventoryModel>.Instance;
            if (basis == material || !EligibleBook(basis) || !EligibleBook(material) ||
                !ReferenceEquals(library.GetBookByInstanceId(basis.instanceId), basis) ||
                !ReferenceEquals(library.GetBookByInstanceId(material.instanceId), material))
                return Fail("FusionInvalidBooks", out error);
            if (resistance < -1 || resistance > 5) return Fail("FusionInvalidResistance", out error);
            if (legend != null && (!CoreFusionLore.CanUse(legend) ||
                !ReferenceEquals(legend, ItemXmlDataList.instance.GetCardItem(legend.id, true)) ||
                !LegacyMaterials(forbidden).Contains(legend)))
                return Fail("FusionInvalidLegend", out error);
            var selected = passives?.ToList() ?? new List<LorId>();
            var candidates = Passives(basis, material).ToDictionary(p => p.id);
            if (selected.Any(id => id == null || !candidates.ContainsKey(id)) ||
                selected.Distinct().Count() != selected.Count || (!forbidden &&
                    selected.Sum(id => (long)PassiveCost(candidates[id])) + CoreFusionLore.Cost(legend) > CostLimit))
                return Fail("FusionInvalidPassives", out error);

            var recipe = new CoreFusionRecipe
            {
                InstanceId = basis.instanceId, MaterialInstanceId = material.instanceId,
                Basis = basis.BookId, Material = material.BookId, OriginalHp = basis.HP,
                Hp = ResultHp(basis, material, forbidden), Resistance = resistance, Forbidden = forbidden,
                Break = ResultBreak(basis, material, forbidden), OriginalBreak = basis.Break,
                ResistValue = resistance < 0 ? AtkResist.None : Resistance(material, resistance),
                OriginalResistance = resistance < 0 ? AtkResist.None : Resistance(basis, resistance),
                Passives = selected, Legend = legend?.id ?? LorId.None, Name = name
            };
            var undo = new FusionSnapshot(basis, material, resistance, legend != null);
            try
            {
                if (legend != null)
                {
                    var cards = Singleton<InventoryModel>.Instance;
                    int count = CreatedPageInventory.Count(CreatedPageInventory.Stock(cards), legend.id);
                    if (count <= 0 || !cards.RemoveCard(legend.id, 1) ||
                        CreatedPageInventory.Count(CreatedPageInventory.Stock(cards), legend.id) != count - 1)
                        throw new InvalidOperationException(L10n.Get("FusionInvalidLegend"));
                }
                if (!HoldLoadedMaterial(library, recipe, material))
                    throw new InvalidOperationException(L10n.Get("FusionInvalidBooks"));
                Recipes.Add(basis.instanceId, recipe);
                ApplyDefinition(basis, recipe);
                RestoreInnatePassives(basis);
                if (!(save ?? CompositionStore.SaveGame)())
                    throw new InvalidOperationException(L10n.Get("CoreSaveFailed"));
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                Recipes.Remove(basis.instanceId);
                undo.Restore(basis, material);
                using (var report = CreationDiagnostic.Begin("core-fusion"))
                {
                    report.Stage("rollback");
                    report.Detail("core.base", recipe.Basis);
                    report.Detail("core.material", recipe.Material);
                    report.Detail("core.instance", recipe.InstanceId);
                    report.Detail("core.legend", recipe.Legend);
                    report.Report("Key page fusion cancelled; ingredients restored", ex);
                }
                error = L10n.Format("FusionCreateCancelled", ex.Message);
                return false;
            }
        }

        private static bool Fail(string key, out string error)
        {
            error = L10n.Get(key);
            return false;
        }

        private static void RestoreInnatePassives(BookModel book)
        {
            var ids = book.equipeffect.PassiveList;
            var rows = book.GetPassiveModelList();
            rows.Clear();
            var expected = new HashSet<LorId>();
            // A donor mod can list a passive twice or refer to a missing dependency.
            // Native SortPassive inserts at the original XML index, even after skipping
            // an absent/duplicate row. Use only resolved rows when releasing such a book.
            if (!IsFused(book))
            {
                var valid = ResolvedInnateIds(ids);
                expected.UnionWith(valid);
                if (valid.Count != ids.Count)
                {
                    foreach (var id in valid) rows.Add(new PassiveModel(id, book.instanceId));
                    while (rows.Count < book.ClassInfo.SuccessionPossibleNumber)
                        rows.Add(new PassiveModel(LorId.None, book.instanceId, 1));
                    InitializePassiveReservations(book);
                    return;
                }
            }
            else expected.UnionWith(ids.Where(id => id != 9999999));
            book.TryGainUniquePassive();
            var actual = book.GetPassiveModelList().Where(p => p.originpassive != null && p.originpassive.id != 9999999)
                .Select(p => p.originpassive.id).ToList();
            if (actual.Count != expected.Count || !expected.SetEquals(actual))
                throw new InvalidOperationException(L10n.Get("FusionInvalidPassives"));
            InitializePassiveReservations(book);
        }

        internal static void InitializePassiveReservations(BookModel book)
        {
            // The native constructor only sets originData. Equipment/attribution
            // queries can inspect reservedData before the next attribution popup opens.
            foreach (var row in book.GetPassiveModelList())
                if (row.reservedData == null && row.originData?.currentpassive != null) row.InitReservedData();
        }

        private sealed class FusionSnapshot
        {
            private readonly BookXmlInfo original;
            private readonly int oldHp, oldBreak, resistance;
            private readonly AtkResist oldResistance;
            private readonly List<PassiveModel> passives;
            private readonly List<BookModel> books;
            private readonly int position, basisPosition;
            private readonly CreatedPageInventory.Snapshot stock;
            private readonly List<BookModel> discarded = new List<BookModel>();

            internal FusionSnapshot(BookModel basis, BookModel material, int resistance, bool takesCard = false)
            {
                var library = Singleton<BookInventoryModel>.Instance;
                original = basis.ClassInfo;
                oldHp = basis.HP;
                oldBreak = basis.Break;
                this.resistance = resistance;
                if (resistance >= 0) oldResistance = Resistance(basis, resistance);
                passives = new List<PassiveModel>(basis.GetPassiveModelList());
                books = BookList(library);
                position = books.IndexOf(material);
                basisPosition = books.IndexOf(basis);
                if (takesCard) stock = new CreatedPageInventory.Snapshot(CreatedPageInventory.Stock(Singleton<InventoryModel>.Instance));
            }

            internal void Discard(BookModel book)
            {
                if (!Singleton<BookInventoryModel>.Instance.RemoveBook(book))
                    throw new InvalidOperationException(L10n.Get("FusionCannotDismantle"));
                discarded.Add(book);
                // Leave the decks untouched until the save commits. A rollback can then
                // restore the inventory counts without having to reconstruct four decks.
                foreach (var deck in book.GetDeckAll_nocopy())
                    foreach (var card in deck.GetCardList_nocopy())
                        if (card != null && !card.isError)
                            CreatedPageInventory.Add(Singleton<InventoryModel>.Instance, card.id, 1, null);
            }

            internal void Restore(BookModel basis, BookModel material)
            {
                if (PageProtection.IsBroken(original)) SetXmlInfo(basis, original);
                else Definition(basis) = original;
                basis.SetHp(oldHp);
                basis.SetBp(oldBreak);
                if (resistance >= 0) SetResistance(basis, resistance, oldResistance);
                var rows = basis.GetPassiveModelList();
                rows.Clear();
                rows.AddRange(passives);
                if (discarded.Count > 0)
                {
                    var counts = CountCache(Singleton<BookInventoryModel>.Instance);
                    foreach (var book in discarded) counts.AddBookCount(book.BookId);
                    if (!books.Contains(basis)) books.Insert(basisPosition, basis);
                }
                if (position < 0) books.Remove(material);
                else if (!books.Contains(material)) books.Insert(position, material);
                stock?.Restore(Singleton<InventoryModel>.Instance);
            }
        }
    }
}
