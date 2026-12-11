using System;
using System.Collections.Generic;
using System.Linq;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPSaveBattleFormation
{
    internal static class FormationEquipment
    {
        internal static FormationPreset Capture(SephirahType floor)
        {
            var result = new FormationPreset { Floor = floor };
            foreach (var unit in OpenFloor(floor).GetUnitDataList())
            {
                var book = unit.bookItem;
                var member = new MemberPreset
                {
                    Name = unit.name, DefaultBook = book == unit.defaultBook,
                    FixedCharacter = unit.IsChangeItemLock(), FixedDeck = book.IsFixedDeck(),
                    Book = PageRef.FromBook(book), BookInstance = book.instanceId,
                    CurrentDeck = book.GetCurrentDeckIndex(), Donors = EquipmentAttribution.Capture(book),
                    Extended = CompositionBridge.Capture(book)
                };
                if (!book.IsFixedDeck())
                {
                    var decks = book.GetDeckAll_nocopy();
                    for (int i = 0; i < (book.IsMultiDeck() ? decks.Count : 1); i++)
                        member.Decks.Add(new DeckPreset { Cards = decks[i].GetCardList_nocopy().Select(c => PageRef.From(c.id)).ToList() });
                }
                result.Members.Add(member);
            }
            if (result.Members.Count == 0) throw new InvalidOperationException("No available librarians.");
            return result;
        }

        private static LibraryFloorModel OpenFloor(SephirahType floor) =>
            LibraryModel.Instance.GetOpenedFloorList().Find(f => f.Sephirah == floor)
            ?? throw new InvalidOperationException("Floor is unavailable.");

        private static bool CanChange(UnitDataModel unit) =>
            unit?.bookItem?.ClassInfo != null && !unit.IsChangeItemLock() && !unit.IsLockUnit() &&
            !unit.isLockUnitForBluePrimary() && !LibraryModel.Instance.IsClearTheBlueReverberationPrimary(unit.OwnerSephirah);

        private sealed class Plan
        {
            internal UnitDataModel Unit;
            internal MemberPreset Saved;
            internal BookModel Original;
            internal BookModel SourceDefault;
            internal BookModel Target;
        }

        internal static List<string> Apply(SephirahType floor, FormationPreset preset, out Action rollback)
        {
            rollback = null;
            var roster = OpenFloor(floor).GetUnitDataList();
            var source = LibraryModel.Instance.GetOpenedFloorList().Find(f => f.Sephirah == preset.Floor)?.GetUnitDataList();
            var plans = new List<Plan>();
            for (int i = 0; i < Math.Min(roster.Count, preset.Members.Count); ++i)
            {
                var saved = preset.Members[i];
                if (saved == null || !CanChange(roster[i])) continue;
                var sourceUnit = source != null && i < source.Count ? source[i] : null;
                plans.Add(new Plan
                {
                    Unit = roster[i], Original = roster[i].bookItem, Saved = saved,
                    SourceDefault = preset.Floor != floor && saved.DefaultBook && CanChange(sourceUnit)
                        ? sourceUnit.defaultBook : null
                });
            }
            var inventory = Singleton<BookInventoryModel>.Instance.GetBookList_equip();
            var movableOwners = new HashSet<UnitDataModel>(LibraryModel.Instance.GetOpenedFloorList()
                .SelectMany(f => f.GetUnitDataList()).Where(CanChange));
            while (plans.Count > 0)
            {
                var changes = new EquipmentChanges();
                var targets = new HashSet<BookModel>();
                var activeUnits = new HashSet<UnitDataModel>(plans.Select(p => p.Unit));
                Plan current = null;
                void Each(Action<Plan> operation)
                {
                    foreach (var plan in plans)
                    {
                        current = plan;
                        operation(plan);
                    }
                }
                try
                {
                    var needed = new HashSet<BookModel>();
                    var futureDonors = new HashSet<BookModel>();
                    Each(p => CollectRequested(p.Saved, needed, futureDonors));
                    // Old and new outfits can use the very same physical page in different
                    // roles. Release those links before resolving the new wearers and donors.
                    // The retry starts from the checkpoint and excludes any skipped wearer.
                    Each(p => EquipmentAttribution.ReleaseNeeded(p.Original, needed, futureDonors, changes));
                    Each(p =>
                    {
                        p.Target = FindBook(p, inventory, targets, roster, activeUnits, movableOwners, plans);
                        Require(p.Target != null && ValidDecks(p));
                        targets.Add(p.Target);
                    });
                    // Release all participating decks first, so a swap or a rare page can
                    // move between two members even when the inventory starts at zero.
                    Each(p =>
                    {
                        changes.Track(p.Unit);
                        changes.Track(p.Target);
                        if (p.Target.owner != null && p.Target.owner != p.Unit)
                        {
                            var owner = p.Target.owner;
                            changes.Track(owner);
                            Equip(owner, owner.defaultBook);
                        }
                        EquipmentAttribution.Clear(p.Target, changes);
                        EmptyDecks(p.Target);
                    });
                    Each(p => Equip(p.Unit, p.Target));
                    Each(p => Require(EquipmentAttribution.Apply(p.Target, p.Saved.Donors,
                        p.SourceDefault, targets, inventory, changes)));
                    Each(p => RestoreDecks(p, plans, targets, changes));
                    Each(p => Require(CompositionBridge.Apply(p.Target, p.Saved.Extended, changes.Track, p.SourceDefault)));
                    rollback = changes.Rollback;
                    break;
                }
                catch (Exception ex)
                {
                    changes.Rollback();
                    if (current == null) throw;
                    Debug.LogWarning("[SaveBattleFormation] Skipped " + current.Unit.name + ": " + ex.Message);
                    plans.Remove(current);
                }
            }
            // Only the plans left after the final retry were applied. Report once per
            // requested slot, in the same order as the portraits on the target floor.
            var skippedNames = new List<string>();
            for (int i = 0; i < preset.Members.Count; ++i)
            {
                var unit = i < roster.Count ? roster[i] : null;
                if (unit != null && plans.Any(plan => plan.Unit == unit)) continue;
                string name = unit?.name ?? preset.Members[i]?.Name;
                skippedNames.Add(string.IsNullOrWhiteSpace(name) ? L10n.Format("LibrarianSlot", i + 1) : name);
            }
            return skippedNames;
        }

        private static void CollectRequested(MemberPreset member, HashSet<BookModel> needed, HashSet<BookModel> futureDonors)
        {
            Require(member.Book != null && member.Donors != null && member.Extended != null);
            void Reserve(int instance, LorId id, string fusionId, bool donor)
            {
                var book = Singleton<BookInventoryModel>.Instance.GetBookByInstanceId(instance);
                if (!CompositionBridge.MatchesBook(book, id, instance, fusionId)) return;
                needed.Add(book);
                if (donor) futureDonors.Add(book);
            }
            if (!member.DefaultBook) Reserve(member.BookInstance, member.Book.ToId(), member.Book.FusionId, false);
            foreach (var donor in member.Donors) Reserve(donor.Instance, donor.Book.ToId(), donor.Book.FusionId, true);
            foreach (var donor in member.Extended) Reserve(donor.InstanceId, new LorId(donor.Package ?? "", donor.BookId), donor.FusionId, true);
        }

        private static BookModel FindBook(Plan plan, List<BookModel> books, HashSet<BookModel> chosen,
            List<UnitDataModel> roster, HashSet<UnitDataModel> activeUnits, HashSet<UnitDataModel> movableOwners, List<Plan> plans)
        {
            var id = plan.Saved.Book.ToId();
            if (plan.Saved.DefaultBook)
            {
                var basic = plan.Unit.defaultBook;
                if (!string.IsNullOrEmpty(plan.Saved.Book.FusionId) || (plan.Saved.FixedCharacter && basic.BookId != id)) return null;
                return basic;
            }
            // The saved physical page carries its cards and donors. An unused duplicate
            // can be bare, so try it only when the original cannot be transferred.
            return books.Where(b => CompositionBridge.MatchesBook(b, id, plan.Saved.BookInstance, plan.Saved.Book.FusionId) &&
                    !chosen.Contains(b) && !b.ClassInfo.canNotEquip && b.basicBookOwner == null &&
                    !plans.Any(other => other != plan && !other.Saved.DefaultBook &&
                        other.Saved.BookInstance == b.instanceId && other.Saved.Book != null &&
                        CompositionBridge.MatchesBook(b, other.Saved.Book.ToId(), other.Saved.BookInstance, other.Saved.Book.FusionId)) &&
                    (b.BookId != 250022 || plan.Unit.IsGebura()) && b.CanEquipBookByGivePassive() &&
                    CompositionBridge.CanEquip(b) &&
                    (b.owner == null || (movableOwners.Contains(b.owner) && (!roster.Contains(b.owner) || activeUnits.Contains(b.owner)))))
                .OrderBy(b => b.instanceId == plan.Saved.BookInstance ? 0 : 1)
                .ThenBy(b => b.owner == null || activeUnits.Contains(b.owner) ? 0 : 1)
                .ThenBy(b => b.owner == plan.Unit ? 0 : b.owner == null ? 1 : 2)
                .FirstOrDefault();
        }

        private static bool ValidDecks(Plan p)
        {
            var shape = p.Saved;
            if (shape.Donors == null || shape.Extended == null || shape.Decks == null || p.Target.IsFixedDeck() != shape.FixedDeck) return false;
            if (shape.FixedDeck) return p.Target.BookId == shape.Book.ToId();
            int count = p.Target.IsMultiDeck() ? p.Target.GetDeckAll_nocopy().Count : 1;
            return shape.Decks.Count == count && shape.CurrentDeck >= 0 && shape.CurrentDeck < count &&
                shape.Decks.All(d => d?.Cards != null && d.Cards.Count <= p.Target.GetDeckSize() &&
                    d.Cards.All(card => card != null && ValidCard(card.ToId())));
        }

        private static bool ValidCard(LorId id)
        {
            var definition = ItemXmlDataList.instance.GetCardItem(id, true);
            return definition != null && !definition.isError && definition.id == id && CompositionBridge.IsAvailableCard(id);
        }

        private static void RestoreDecks(Plan plan, List<Plan> plans, HashSet<BookModel> targets, EquipmentChanges changes)
        {
            if (plan.Saved.FixedDeck) return;
            var inventory = Singleton<InventoryModel>.Instance;
            for (int i = 0; i < plan.Saved.Decks.Count; ++i)
            {
                plan.Target.ChangeDeck(i);
                foreach (var card in plan.Saved.Decks[i].Cards)
                {
                    var id = card.ToId();
                    var definition = ItemXmlDataList.instance.GetCardItem(id, true);
                    if (!definition.optionList.Contains(CardOption.Basic) && inventory.GetCardCount(id) < 1)
                    {
                        // Draw missing copies only from pages displaced by this operation
                        // or from the original librarian's non-transferable default page.
                        var spares = plans.Select(p => p.Original).Concat(new[] { plan.SourceDefault });
                        Require(spares.Where(b => b != null && !targets.Contains(b) && !b.IsFixedDeck() &&
                            !b.IsLockByBluePrimary()).Distinct().Any(b => ReturnOne(b, id, changes)));
                    }
                    Require(plan.Unit.AddCardFromInventory(id) == CardEquipState.Equippable);
                }
            }
            plan.Target.ChangeDeck(plan.Saved.CurrentDeck);
        }

        private static bool ReturnOne(BookModel book, LorId id, EquipmentChanges changes)
        {
            var deck = book.GetDeckAll_nocopy().Find(d => d.GetCardList_nocopy().Exists(c => c.id == id));
            if (deck == null) return false;
            changes.Track(book);
            return deck.MoveCardToInventory(id);
        }

        internal static void EmptyDecks(BookModel book)
        {
            if (book.IsFixedDeck()) return;
            var inventory = Singleton<InventoryModel>.Instance;
            var expectedStock = book.GetDeckAll_nocopy().SelectMany(d => d.GetCardList_nocopy())
                .Where(c => !c.optionList.Contains(CardOption.Basic)).GroupBy(c => c.id)
                .ToDictionary(g => g.Key, g => inventory.GetCardCount(g.Key) + g.Count());
            book.EmptyDeckToInventoryAll();
            Require(book.GetDeckAll_nocopy().All(d => d.IsDeckEmpty()) &&
                expectedStock.All(pair => inventory.GetCardCount(pair.Key) == pair.Value));
        }

        private static void Equip(UnitDataModel unit, BookModel book)
        {
            if (unit.bookItem == book) return;
            // The native routine returns a deck-size warning flag, including false on
            // success. Batch deck restoration above handles its usual re-equip pass.
            unit.EquipBookForUI(book == unit.defaultBook ? null : book, isEnemySetting: true);
            Require(unit.bookItem == book);
        }

        internal static bool Clear(SephirahType floor, bool all, out Action rollback)
        {
            var floors = all ? LibraryModel.Instance.GetOpenedFloorList() : new List<LibraryFloorModel> { OpenFloor(floor) };
            var committed = new List<Action>();
            bool complete = true;
            try
            {
                foreach (var unit in floors.SelectMany(f => f.GetUnitDataList()))
                {
                    if (!CanChange(unit)) { complete = false; continue; }
                    var changes = new EquipmentChanges();
                    try
                    {
                        changes.Track(unit);
                        foreach (var book in new[] { unit.bookItem, unit.defaultBook }.Distinct())
                        {
                            changes.Track(book);
                            EquipmentAttribution.Clear(book, changes);
                            EmptyDecks(book);
                        }
                        Equip(unit, unit.defaultBook);
                        committed.Add(changes.Rollback);
                    }
                    catch (Exception ex)
                    {
                        changes.Rollback();
                        complete = false;
                        Debug.LogWarning("[SaveBattleFormation] Skipped " + unit.name + ": " + ex.Message);
                    }
                }
            }
            catch
            {
                for (int i = committed.Count - 1; i >= 0; --i) committed[i]();
                throw;
            }
            rollback = committed.Count == 0 ? (Action)null : () =>
            {
                for (int i = committed.Count - 1; i >= 0; --i) committed[i]();
            };
            return complete;
        }

        private static void Require(bool success)
        {
            if (!success) throw new InvalidOperationException("Equipment is unavailable or restricted.");
        }
    }
}
