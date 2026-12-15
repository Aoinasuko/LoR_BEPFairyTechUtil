using System;
using System.Collections.Generic;
using System.Linq;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPSaveBattleFormation
{
    // Restore live objects in place. Reloading a whole save would invalidate the game's
    // open menus and the key-page references that PageAppend uses for reservations.
    internal sealed class EquipmentChanges
    {
        private static readonly AccessTools.FieldRef<UnitDataModel, BookModel> Worn =
            typeof(UnitDataModel).FieldRefAccess<BookModel>("_bookItem");
        private static readonly AccessTools.FieldRef<UnitDataModel, BookModel> Appearance =
            typeof(UnitDataModel).FieldRefAccess<BookModel>("_CustomBookItem");
        private readonly HashSet<UnitDataModel> units = new HashSet<UnitDataModel>();
        private readonly HashSet<BookModel> books = new HashSet<BookModel>();
        private readonly List<Action> undo = new List<Action>();

        internal EquipmentChanges()
        {
            var stock = Singleton<InventoryModel>.Instance.GetCardListOrigin();
            var items = stock.Select(row => new KeyValuePair<DiceCardItemModel, int>(row, row.num)).ToList();
            undo.Add(() =>
            {
                stock.Clear();
                foreach (var item in items)
                {
                    item.Key.num = item.Value;
                    stock.Add(item.Key);
                }
            });
            undo.Add(CompositionBridge.Checkpoint());
        }

        internal void Track(UnitDataModel unit)
        {
            if (unit == null || !units.Add(unit)) return;
            var worn = Worn(unit);
            var appearance = Appearance(unit);
            undo.Add(() =>
            {
                Worn(unit) = worn;
                Appearance(unit) = appearance;
            });
            Track(unit.bookItem);
        }

        internal void Track(BookModel book)
        {
            if (book == null || !books.Add(book)) return;
            var owner = book.owner;
            var current = book.GetCurrentDeckIndex();
            var decks = book.GetDeckAll_nocopy().Select(deck => deck.GetAllCardList()).ToList();
            var origin = Copy(book.originData);
            var reserved = Copy(book.reservedData);
            var passives = book.GetPassiveModelList().Select(passive => new
            {
                Passive = passive, Origin = Copy(passive.originData), Reserved = Copy(passive.reservedData)
            }).ToList();
            undo.Add(() =>
            {
                book.SetOwner(owner);
                for (int i = 0; i < decks.Count; ++i)
                {
                    var cards = book.GetDeckAll_nocopy()[i].GetCardList_nocopy();
                    cards.Clear();
                    cards.AddRange(decks[i]);
                }
                book.ChangeDeck(current);
                book.originData = origin;
                book.reservedData = reserved;
                foreach (var state in passives)
                {
                    state.Passive.originData = state.Origin;
                    state.Passive.reservedData = state.Reserved;
                }
            });
        }

        private static BookModel.BookEquipedBookSavedData Copy(BookModel.BookEquipedBookSavedData state)
        {
            if (state == null) return null;
            var result = new BookModel.BookEquipedBookSavedData { equipedPassiveBookInstanceId = state.equipedPassiveBookInstanceId };
            result.equipedBookIdListInPassive.AddRange(state.equipedBookIdListInPassive);
            return result;
        }

        private static PassiveModel.PassiveModelSavedData Copy(PassiveModel.PassiveModelSavedData state) =>
            state == null ? null : new PassiveModel.PassiveModelSavedData(state.currentpassive, state.receivepassivebookId, state.givePassiveBookId);

        internal void Rollback()
        {
            for (int i = undo.Count - 1; i >= 0; --i) undo[i]?.Invoke();
            undo.Clear();
        }
    }
}
