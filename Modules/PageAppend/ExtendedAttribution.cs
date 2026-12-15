using System;
using System.Collections.Generic;
using System.Linq;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    // The editor owns its draft. Native origin/reserved attribution data always describes
    // ordinary attribution, including while the extended editor is open or a save is written.
    internal sealed class AttributionDraft
    {
        internal const int DonorLimit = 4, CostLimit = 12;
        internal readonly BookModel Target;
        internal readonly List<BookModel> Donors = new List<BookModel>();
        private readonly Dictionary<BookModel, List<PassiveXmlInfo>> selected = new Dictionary<BookModel, List<PassiveXmlInfo>>();

        internal AttributionDraft(BookModel target) { Target = target; }

        internal List<PassiveXmlInfo> GetPassives(BookModel donor) =>
            selected.TryGetValue(donor, out var list) ? new List<PassiveXmlInfo>(list) : new List<PassiveXmlInfo>();

        internal IEnumerable<PassiveXmlInfo> Passives => Donors.SelectMany(d => selected[d]);
        internal int Cost => Passives.Sum(p => p.cost);
        internal int Limit => CostLimit + (BEPFTU.Base.BattleSymbolServices.SymbolBonus?.Invoke(Target) ?? 0);

        internal bool CanAddDonor(BookModel donor) => Donors.Count < DonorLimit && !Donors.Contains(donor)
            && ExtendedAttribution.AvailableTo(Target, donor);

        internal bool AddDonor(BookModel donor)
        {
            if (!CanAddDonor(donor)) return false;
            Donors.Add(donor);
            selected.Add(donor, new List<PassiveXmlInfo>());
            return true;
        }

        internal void RemoveDonor(BookModel donor)
        {
            Donors.Remove(donor);
            selected.Remove(donor);
        }

        internal bool IsSelected(BookModel donor, LorId id) =>
            selected.TryGetValue(donor, out var list) && list.Exists(p => p.id == id);

        internal static bool Conflicts(PassiveXmlInfo a, PassiveXmlInfo b) =>
            a != null && b != null && (a.id == b.id || (a.InnerTypeId != -1 && a.InnerTypeId == b.InnerTypeId));

        internal static bool CanTransfer(PassiveXmlInfo p) =>
            p != null && p.id != 9999999 && p.CanGivePassive && !p.isError && !p.isLock;

        private PassiveXmlInfo Candidate(BookModel donor, LorId id)
        {
            if (!selected.ContainsKey(donor)) return null;
            return donor.GetPassiveModelList().Select(p => p.originpassive)
                .FirstOrDefault(p => CanTransfer(p) && p.id == id);
        }

        internal bool CanSelect(BookModel donor, LorId id)
        {
            var candidate = Candidate(donor, id);
            return candidate != null && (long)Cost + candidate.cost <= Limit &&
                !Target.GetPassiveModelList().Any(p => Conflicts(p.originData?.currentpassive, candidate)) &&
                !Passives.Any(p => Conflicts(p, candidate));
        }

        internal bool Select(BookModel donor, LorId id)
        {
            if (!CanSelect(donor, id)) return false;
            selected[donor].Add(Candidate(donor, id));
            return true;
        }

        internal void Deselect(BookModel donor, LorId id)
        {
            if (selected.TryGetValue(donor, out var list)) list.RemoveAll(p => p.id == id);
        }

        internal bool Commit(out string error) => ExtendedAttribution.Commit(this, CompositionStore.SaveGame, out error);

        internal AttributionDraft Copy()
        {
            var copy = new AttributionDraft(Target);
            foreach (var donor in Donors)
            {
                copy.Donors.Add(donor);
                copy.selected.Add(donor, GetPassives(donor));
            }
            return copy;
        }
    }

    internal static partial class ExtendedAttribution
    {
        private static readonly Dictionary<BookModel, AttributionDraft> Assigned = new Dictionary<BookModel, AttributionDraft>();
        internal static bool HasData => !BEPFTU.Base.ExplorationServices.Active && Assigned.Count > 0;

        internal static int BonusRequired(BookModel target) =>
            Assigned.TryGetValue(target, out var draft) ? Math.Max(0, draft.Cost - AttributionDraft.CostLimit) : 0;

        internal static List<PassiveXmlInfo> GetPassives(BookModel target)
        {
            if (TryGetDetached(target, out var detached)) return detached;
            return target != null && Assigned.TryGetValue(target, out var draft) ? draft.Passives.ToList() : new List<PassiveXmlInfo>();
        }

        internal static List<PassiveXmlInfo> GetDisplayedPassives(BookModel book)
        {
            var wearer = book?.owner ?? book?.basicBookOwner;
            if (wearer?.EnemyUnitId != null && !wearer.EnemyUnitId.IsNone() && wearer.bookItem == book)
                return EnemyAttributionCatalog.ForUnit(wearer.EnemyUnitId, book);
            return GetPassives(book);
        }

        internal static BookModel Recipient(BookModel donor) =>
            donor == null ? null : Assigned.Values.FirstOrDefault(d => d.Donors.Contains(donor))?.Target;

        internal static bool AvailableTo(BookModel target, BookModel donor)
        {
            if (donor == null || donor == target || donor.owner != null || donor.ClassInfo == null || donor.ClassInfo.isError ||
                donor.originData.equipedPassiveBookInstanceId != -1 || donor.originData.equipedBookIdListInPassive.Count > 0 ||
                Assigned.ContainsKey(donor) || !ReferenceEquals(Singleton<BookInventoryModel>.Instance.GetBookByInstanceId(donor.instanceId), donor))
                return false;
            var recipient = Recipient(donor);
            return (recipient == null || recipient == target) && donor.GetPassiveModelList().Any(p =>
                p.originpassive != null && p.originpassive.id != 9999999 && p.originpassive.CanGivePassive && !p.originpassive.isLock);
        }

        private static bool CanReceive(BookModel target) => target?.ClassInfo != null && !target.ClassInfo.isError &&
            target.originData.equipedPassiveBookInstanceId == -1 && Recipient(target) == null && IsOwned(target);

        internal static AttributionDraft Begin(BookModel target)
        {
            if (!CompositionStore.StoryCleared || CompositionPersistence.StorageWarning != null || !CanReceive(target)) return null;
            return Assigned.TryGetValue(target, out var saved) ? saved.Copy() : new AttributionDraft(target);
        }

        internal static bool Commit(AttributionDraft draft, Func<bool> save, out string error)
        {
            error = CompositionPersistence.StorageWarning;
            if (error != null) return false;
            error = L10n.Get("ExtAttributionInvalid");
            if (draft == null || !CompositionStore.StoryCleared || !CanReceive(draft.Target)) return false;
            var accepted = new AttributionDraft(draft.Target);
            foreach (var donor in draft.Donors)
            {
                if (!accepted.AddDonor(donor)) return false;
                foreach (var passive in draft.GetPassives(donor))
                    if (!accepted.Select(donor, passive.id)) return false;
            }
            Assigned.TryGetValue(draft.Target, out var previous);
            // As with normal attribution, return the combat pages of newly reserved donors.
            var newDonors = accepted.Donors.Where(b => (previous == null || !previous.Donors.Contains(b)) && !b.IsEmptyDeckAll()).ToList();
            var decks = newDonors.SelectMany(b => b.GetDeckAll_nocopy()).Distinct()
                .ToDictionary(d => d, d => new List<DiceCardXmlInfo>(d.GetCardList_nocopy()));
            var stock = Singleton<InventoryModel>.Instance.GetCardListOrigin();
            var quantities = newDonors.Count == 0 ? null : stock.Select(s => new KeyValuePair<DiceCardItemModel, int>(s, s.num)).ToList();
            try
            {
                Set(accepted);
                foreach (var donor in newDonors) donor.EmptyDeckToInventoryAll();
                if (!save()) throw new InvalidOperationException(L10n.Get("CoreSaveFailed"));
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                if (previous == null) Assigned.Remove(draft.Target);
                else Set(previous);
                foreach (var pair in decks)
                {
                    var cards = pair.Key.GetCardList_nocopy();
                    cards.Clear();
                    cards.AddRange(pair.Value);
                }
                if (quantities != null)
                {
                    stock.Clear();
                    foreach (var pair in quantities) { pair.Key.num = pair.Value; stock.Add(pair.Key); }
                }
                error = L10n.Format("CoreCreateCancelled", ex.Message);
                return false;
            }
        }

        private static void Set(AttributionDraft draft)
        {
            if (draft.Donors.Count == 0) Assigned.Remove(draft.Target);
            else Assigned[draft.Target] = draft;
        }

        internal static void Forget(BookModel book)
        {
            if (book == null || !HasData) return;
            Assigned.Remove(book);
            var owner = Recipient(book);
            if (owner == null) return;
            var assignment = Assigned[owner];
            assignment.RemoveDonor(book);
            Set(assignment);
        }
    }
}
