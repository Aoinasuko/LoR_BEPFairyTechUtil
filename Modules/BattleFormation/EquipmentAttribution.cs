using System;
using System.Collections.Generic;
using System.Linq;

namespace BEPSaveBattleFormation
{
    internal static class EquipmentAttribution
    {
        internal static List<DonorPreset> Capture(BookModel target)
        {
            var result = new List<DonorPreset>();
            foreach (var id in target.originData.equipedBookIdListInPassive)
            {
                var donor = Singleton<BookInventoryModel>.Instance.GetBookByInstanceId(id);
                if (donor == null) throw new InvalidOperationException("Missing attributed key page " + id);
                result.Add(new DonorPreset
                {
                    Instance = id, Book = PageRef.FromBook(donor),
                    Passives = target.GetSuccessionPassivesByBook(donor, true)
                        .Select(p => PageRef.From(p.originData.currentpassive.id)).ToList()
                });
            }
            return result;
        }

        private static void SyncReserved(BookModel book)
        {
            book.InitReservedDataForPassiveSuccession();
            foreach (var passive in book.GetPassiveModelList()) passive.InitReservedData();
        }

        private static void Release(BookModel target, BookModel donor, EquipmentChanges changes)
        {
            changes.Track(target);
            changes.Track(donor);
            target.UnEquipGivePassiveBook(donor, true);
            SyncReserved(donor);
            SyncReserved(target);
        }

        internal static void Clear(BookModel target, EquipmentChanges changes)
        {
            foreach (var id in target.originData.equipedBookIdListInPassive.ToArray())
            {
                var donor = Singleton<BookInventoryModel>.Instance.GetBookByInstanceId(id);
                if (donor == null) throw new InvalidOperationException("Missing native donor " + id);
                Release(target, donor, changes);
            }
            if (!CompositionBridge.Clear(target)) throw new InvalidOperationException("Extended attribution could not be released.");
        }

        internal static void ReleaseNeeded(BookModel original, HashSet<BookModel> needed, HashSet<BookModel> futureDonors, EquipmentChanges changes)
        {
            // A page that will itself become a donor cannot still receive abilities.
            if (futureDonors.Contains(original))
            {
                Clear(original, changes);
                return;
            }
            foreach (var donor in original.GetEquipedBookList(true))
                if (needed.Contains(donor)) Release(original, donor, changes);
            foreach (var saved in CompositionBridge.Capture(original))
            {
                var donor = Singleton<BookInventoryModel>.Instance.GetBookByInstanceId(saved.InstanceId);
                if (donor != null && needed.Contains(donor) && !CompositionBridge.ReleaseDonor(original, donor))
                    throw new InvalidOperationException("Extended donor could not be released.");
            }
        }

        internal static bool Apply(BookModel target, List<DonorPreset> saved, BookModel transferSource,
            HashSet<BookModel> equipped, List<BookModel> inventory, EquipmentChanges changes)
        {
            if (saved.Count == 0) return true;
            if (saved.Count > 4 || !LibraryModel.Instance.CanPassiveSuccession()) return false;
            changes.Track(target);
            SyncReserved(target);
            var donors = new List<BookModel>();
            foreach (var spec in saved)
            {
                if (spec?.Book == null || spec.Passives == null) return false;
                var candidates = inventory.Where(b => CompositionBridge.MatchesBook(b, spec.Book.ToId(), spec.Instance, spec.Book.FusionId) &&
                    b.owner == null && b.basicBookOwner == null && !equipped.Contains(b) &&
                    !donors.Contains(b) && !CompositionBridge.IsDonorUnavailable(b) && !b.IsLockByBluePrimary())
                    .OrderBy(b => b.instanceId == spec.Instance ? 0 : 1).ToList();
                var donor = candidates.FirstOrDefault(b => b.CanToGivePassiveBook(true));
                if (donor == null && transferSource != null)
                {
                    donor = candidates.Find(b => b.instanceId == spec.Instance &&
                        transferSource.originData.equipedBookIdListInPassive.Contains(b.instanceId) &&
                        new HashSet<LorId>(transferSource.GetSuccessionPassivesByBook(b, true).Select(p => p.originData.currentpassive.id))
                            .SetEquals(spec.Passives.Select(p => p.ToId())));
                    if (donor != null) Release(transferSource, donor, changes);
                }
                if (donor == null) return false;
                changes.Track(donor);
                SyncReserved(donor);
                if (!target.EquipGivePassiveBook(donor)) return false;
                donors.Add(donor);
                foreach (var id in spec.Passives)
                {
                    if (id == null) return false;
                    var from = donor.GetPassiveModelList().Find(p => p.originpassive?.id == id.ToId());
                    var to = target.GetPassiveModelList().Find(p => p.reservedData?.currentpassive?.id == 9999999);
                    if (from?.originpassive == null || to == null || !from.CanToGivePassive || from.originpassive.isError ||
                        from.originpassive.isLock || !target.CanSuccessionPassive(from, out _) ||
                        !target.CanSuccessionPassiveByCost(to, from)) return false;
                    target.ChangePassive(to, from);
                    if (!to.IsGiveFromPassiveModel(from)) return false;
                }
            }
            target.ApplyPassiveSuccession();
            foreach (var donor in donors)
            {
                if (!donor.IsEmptyDeckAll()) FormationEquipment.EmptyDecks(donor);
                donor.ApplyPassiveSuccession();
            }
            return true;
        }
    }
}
