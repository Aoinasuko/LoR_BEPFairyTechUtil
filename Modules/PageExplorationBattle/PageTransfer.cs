using System;
using System.Linq;

namespace BEPFTU.PageExplorationBattle
{
    internal static class PageTransfer
    {
        internal static void Move(LibrarySession session, BookModel book, LorId card)
        {
            if (!Exploration.Active || session != Exploration.Session || Reception.Active ||
                (book == null) == (card == null)) throw new InvalidOperationException("ページを移せません。");
            session.Capture();
            KeyPage key = null;
            CombatPage stock = null;
            if (book != null)
            {
                if (!session.Owns(book) || book.owner != null || book.IsEquipedPassiveBook())
                    throw new InvalidOperationException("このコアページは移せません。");
                key = session.Data.Books.Single(x => x.Page.Id == book.BookId.id);
            }
            else
            {
                if (!LibrarySession.IsGenerated(card) || Singleton<InventoryModel>.Instance.GetCardCount(card) < 1)
                    throw new InvalidOperationException("このバトルページは移せません。");
                stock = session.Data.Cards.Single(x => x.Page.Id == card.id);
            }

            var next = session.Data.AfterTransfer(key, stock);
            // Save the destination and the revised exploration inventory in one
            // native snapshot. On a write failure leave the open list intact.
            session.Switch(false);
            try { Commit(next, key?.Page, stock?.Page); }
            finally { session.Switch(true); }

            session.Data.PendingPoints = next.PendingPoints;
            if (book != null) session.RemoveBook(book);
            else session.RemoveCard(stock, 1);
        }

        private static void Commit(ExplorationData next, GeneratedBook book, GeneratedCard card)
        {
            var undoDefinition = CampaignCatalog.Register(book, card);
            Action undoItem = null;
            try
            {
                if (book != null)
                {
                    var shelf = Singleton<BookInventoryModel>.Instance;
                    var added = shelf.CreateBook(CampaignCatalog.Books[book.Id].id);
                    if (added == null) throw new InvalidOperationException("本編にコアページを追加できませんでした。");
                    undoItem = () => shelf.RemoveBook(added);
                }
                else
                {
                    var inventory = Singleton<InventoryModel>.Instance;
                    var id = CampaignCatalog.Cards[card.Id].id;
                    var previous = inventory.GetCardListOrigin().FirstOrDefault(x => x.GetID() == id);
                    int count = previous?.num ?? 0;
                    undoItem = () =>
                    {
                        if (previous != null) previous.num = count;
                        else inventory.GetCardListOrigin().RemoveAll(x => x.GetID() == id);
                    };
                    inventory.AddCard(id);
                    if (inventory.GetCardCount(id) != count + 1)
                        throw new InvalidOperationException("本編にバトルページを追加できませんでした。");
                }
                ExplorationSave.Write(next);
            }
            catch
            {
                undoItem?.Invoke();
                undoDefinition?.Invoke();
                throw;
            }
        }
    }
}
