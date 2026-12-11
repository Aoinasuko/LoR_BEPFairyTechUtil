using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UI;

namespace BEPPageAppend
{
    internal sealed class CompositionRemoval
    {
        private static readonly FieldInfo Floors = AccessTools.Field(typeof(LibraryModel), "_floorList");
        private static readonly FieldInfo Units = AccessTools.Field(typeof(LibraryFloorModel), "_unitDataList");
        private readonly List<Action> undo = new List<Action>();

        internal static CompositionRemoval Apply(LorId id)
        {
            var changes = new CompositionRemoval();
            try
            {
                changes.Remove(Singleton<InventoryModel>.Instance.GetCardListOrigin(), row => row.GetID() == id);
                foreach (var deck in AllDecks())
                    changes.Remove(deck.GetCardList_nocopy(), card => card.id == id);
                var restoreDeferred = SaveProjection.RemoveUnavailable(id.id);
                if (restoreDeferred != null) changes.undo.Add(restoreDeferred);
                return changes;
            }
            catch
            {
                changes.Rollback();
                throw;
            }
        }

        private static IEnumerable<DeckModel> AllDecks()
        {
            var books = new HashSet<BookModel>(Singleton<BookInventoryModel>.Instance.GetBookListAll());
            foreach (var pair in CoreFusionStore.Recipes.Values)
                books.Add(pair.HeldMaterial);
            // Native save includes every unit, including librarians outside the currently open floors.
            foreach (var floor in (List<LibraryFloorModel>)Floors.GetValue(LibraryModel.Instance))
                foreach (var unit in (List<UnitDataModel>)Units.GetValue(floor))
                {
                    books.Add(unit.defaultBook);
                    books.Add(unit.bookItem);
                }
            foreach (var book in books)
                if (book != null)
                    foreach (var deck in book.GetDeckAll_nocopy())
                        yield return deck;
            foreach (var preset in Singleton<DeckListModel>.Instance.DeckListData)
                if (preset?.Deck != null) yield return preset.Deck;
        }

        private void Remove<T>(List<T> list, Predicate<T> matches)
        {
            for (int i = list.Count - 1; i >= 0; --i)
            {
                var item = list[i];
                if (!matches(item)) continue;
                int position = i;
                list.RemoveAt(i);
                undo.Add(() => list.Insert(position, item));
            }
        }

        internal void Rollback()
        {
            for (int i = undo.Count - 1; i >= 0; --i) undo[i]();
            undo.Clear();
        }
    }
}
