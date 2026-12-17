using System;
using System.Collections.Generic;
using System.Linq;
using BEPFTU.Base;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;

namespace BEPFTU.PageExplorationBattle
{
    internal static class PageSale
    {
        private static readonly AccessTools.FieldRef<UIAlarmPopup, TextMeshProUGUI> AlarmText =
            typeof(UIAlarmPopup).FieldRefAccess<TextMeshProUGUI>("txt_alarm");
        private static readonly AccessTools.FieldRef<UIAlarmPopup, UICustomSelectable> NoButton =
            typeof(UIAlarmPopup).FieldRefAccess<UICustomSelectable>("noButton");
        private static bool pressingYes;

        // Ruina's generic close button can also invoke ConfirmEvent(true).
        [HarmonyPatch(typeof(UIAlarmPopup), nameof(UIAlarmPopup.OnYesButton))]
        private static class Confirm
        {
            private static void Prefix() => pressingYes = true;
            private static void Finalizer() => pressingYes = false;
        }

        private static bool Available(LibrarySession session, BookModel book) =>
            session.Owns(book) && book.owner == null && !book.IsEquipedPassiveBook();

        private static void Ask(LibrarySession session, string text, Action apply)
        {
            var popup = UIAlarmPopup.instance;
            var ui = UI.UIController.Instance;
            if (!popup || popup.IsOpened() || !ui) return;
            var phase = ui.CurrentUIPhase;
            bool pending = true;
            popup.SetAlarmText(UIAlarmType.PassiveSuccessionChange, UIAlarmButtonType.YesNo, yes =>
            {
                if (!pending) return;
                pending = false;
                if (!yes || !pressingYes || !Exploration.Active || Exploration.Session != session ||
                    Reception.Active || !ui || UI.UIController.Instance != ui || ui.CurrentUIPhase != phase) return;
                try { apply(); }
                catch (Exception error) { ExplorationUI.Report(error); }
            });
            AlarmText(popup).text = text;
            UIControlManager.Instance.SelectSelectableForcely(NoButton(popup));
        }

        internal static void OfferTransfer(LibrarySession session, BookModel book, LorId card)
        {
            var popup = UIAlarmPopup.instance;
            if (!Exploration.Active || Reception.Active || session != Exploration.Session ||
                !popup || popup.IsOpened() || (book == null) == (card == null)) return;

            var stock = LibrarySession.IsGenerated(card) ? session.Data.Cards.Find(x => x.Page.Id == card.id) : null;
            bool CanMove() => book != null ? Available(session, book) :
                stock != null && session.Data.Cards.Contains(stock) && Singleton<InventoryModel>.Instance.GetCardCount(card) > 0;
            if (!CanMove())
            {
                popup.SetAlarmText(ExplorationUI.Text("装備やデッキから外したページだけを本編に移せます。",
                    "Unequip the page or remove it from a deck before moving it to the campaign."));
                return;
            }

            string name = book != null ? book.GetName() : stock.Page.Name;
            string text = ExplorationUI.Text($"「{name}」を1枚、本編へ移しますか？\n探索の所持数が1枚減り、本編で装備や合成に使えます。",
                $"Move one copy of “{name}” to the campaign?\nIt will leave exploration and become available for equipment or fusion.");
            if (book != null && !book.IsEmptyDeckAll())
                text += ExplorationUI.Text("\nデッキのバトルページは探索の所持品に戻ります。",
                    "\nIts combat pages will return to your exploration inventory.");

            Ask(session, text, () =>
            {
                if (!CanMove()) throw new InvalidOperationException(ExplorationUI.Text(
                    "装備または所持枚数が変わりました。もう一度選択してください。", "Your inventory changed. Select the page again."));
                PageTransfer.Move(session, book, card);
                ExplorationUI.Refresh();
            });
        }

        internal static void Offer(LibrarySession session, List<BookModel> selected, List<LorId> ids, bool bulk)
        {
            var popup = UIAlarmPopup.instance;
            if (!popup || popup.IsOpened()) return;
            var inventory = Singleton<InventoryModel>.Instance;
            var books = selected.Distinct().Where(x => Available(session, x)).ToList();
            var sell = new Dictionary<CombatPage, int>();
            var available = session.Data.Cards.ToDictionary(x => x.Page.Id);
            foreach (var id in ids.Distinct())
            {
                if (!LibrarySession.IsGenerated(id) || !available.TryGetValue(id.id, out var stock)) continue;
                int count = inventory.GetCardCount(id);
                if (count <= 0) continue;
                int amount = bulk ? count : 1;
                sell.Add(stock, amount);
            }
            int total = books.Count + sell.Values.Sum();
            if (total == 0)
            {
                popup.SetAlarmText("売却できるページがありません。基本ページと装備中のページは売却できません。");
                return;
            }
            if (!bulk && total != 1) return;
            int points = SaleTotal(books, sell);
            string title = bulk ? "検索結果のうち、売却できるページを全て" :
                "「" + (books.Count == 1 ? books[0].GetName() : sell.Keys.Single().Page.Name) + "」を";
            string text = title + "売却しますか？\n" + total + "枚で " + points + " PP を獲得";
            if (books.Any(x => !x.IsEmptyDeckAll())) text += "\nデッキのバトルページは所持品に戻ります。";
            if (ExplorationServices.DepositAndSave == null) text += "\nPPはショップを有効にして次に探索を開くと受け取れます。";
            Ask(session, text, () =>
            {
                session.Capture();
                var loose = session.Data.Loose();
                if (books.Any(x => !Available(session, x)) ||
                    sell.Any(x => !loose.TryGetValue(x.Key.Page.Id, out var n) || n < x.Value || (bulk && n != x.Value)) ||
                    SaleTotal(books, sell) != points)
                    throw new InvalidOperationException(ExplorationUI.Text("売却内容が変わりました。もう一度選択してください。",
                        "The sale details have changed. Select the pages again."));

                int pending = checked(session.Data.PendingPoints + points);
                foreach (var book in books) session.RemoveBook(book);
                foreach (var pair in sell) session.RemoveCard(pair.Key, pair.Value);
                session.Data.PendingPoints = pending;
                ExplorationUI.Refresh();
                Exploration.Save();
            });
        }

        internal static int SaleTotal(IEnumerable<BookModel> books, Dictionary<CombatPage, int> cards) =>
            checked(books.Sum(book => ExplorationServices.PageSalePrice(book.ClassInfo.Chapter, book.GetRarity())) +
                cards.Sum(pair => pair.Value * ExplorationServices.PageSalePrice(pair.Key.Page.Danger, pair.Key.Page.Rarity)));
    }
}
