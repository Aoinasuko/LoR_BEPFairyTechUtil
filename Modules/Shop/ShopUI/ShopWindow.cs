using System;
using System.Collections.Generic;
using System.Linq;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPLibraryShop
{
    internal sealed class ShopWindow : UIPopup
    {
        private const int Columns = 5, VisibleRows = 2;
        private const float Width = 1920, Height = 1080;
        private const float ShelfTop = 194;
        private const float ShelfWidth = 1500, ShelfHeight = 717;
        private const float CellWidth = ShelfWidth / Columns, RowHeight = ShelfHeight / VisibleRows;
        private const float FaceWidth = 224, FaceHeight = 282, PriceTop = RowHeight - 62;
        private static ShopWindow current;
        internal static bool IsOpen => current != null;
        private static readonly AccessTools.FieldRef<UI.UIController, UIPopup[]> LibraryPopups =
            typeof(UI.UIController).FieldRefAccess<UIPopup[]>("allpopup");

        private UI.UIController controller;
        private GameObject previousSelection;
        private bool checkingOtherPopups;
        private ShopPreview previews;
        private ShopSearch search;
        private ShopQuantity quantity;
        private ShopSourceFilter source;
        private ShopSaleConfirmation confirmation;
        private CanvasGroup shopControls;
        private Button sellMatching, notifyPoints;
        private TextMeshProUGUI notifyLabel;
        private RectTransform page, content, tip;
        private AccessoryHoverPopup accessoryTip;
        private ScrollRect scroll;
        private TextMeshProUGUI balance, message, chosen, commitLabel, empty;
        private Button buyTab, symbolTab, sellTab, commit;
        private Image buyUnderline, symbolUnderline, sellUnderline;
        private readonly Dictionary<int, ShopTile> tiles = new Dictionary<int, ShopTile>();
        private List<ShopItem> stock;
        private List<ShopItem> items = new List<ShopItem>();
        private ShopTile hovered;
        private ShopItem selection;
        private enum Tab { Buy, BattleSymbols, Sell }
        private Tab tab;
        private bool selling => tab == Tab.Sell;
        private bool symbols => tab == Tab.BattleSymbols;
        private int firstRow = -1;
        private int session;


        internal static void Show()
        {
            var ui = UI.UIController.Instance;
            if (IsOpen || !ui || ui.CurrentUIPhase != UIPhase.Sephirah || ui.AllCheckOpen()) return;
            var root = new GameObject("BEPLibraryShop.Surface", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            var rect = (RectTransform)root.transform;
            rect.SetParent(ui.PanelRoot, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var popupCanvas = UIPassiveSuccessionPopup.Instance.GetComponentInParent<Canvas>();
            var canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingLayerID = popupCanvas.sortingLayerID;
            canvas.sortingOrder = popupCanvas.sortingOrder - 1;
            root.GetComponent<Image>().color = Color.black;
            current = root.AddComponent<ShopWindow>();
            current.controller = ui;
            try
            {
                // The library keeps its panels and its current floor while this modal is open.
                current.Open();
                LibraryPopups(ui) = LibraryPopups(ui).Concat(new UIPopup[] { current }).ToArray();
                ui.PhaseEnterEvent += current.PhaseChanged;
                current.session = ShopEconomy.OpenSession();
                current.Build();
            }
            catch
            {
                current.Close();
                throw;
            }
        }

        public override void Open()
        {
            base.Open();
            previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        }

        public override bool IsOpened() => !checkingOtherPopups && isActiveAndEnabled;

        private bool HasOtherLibraryPopup()
        {
            checkingOtherPopups = true;
            try { return controller.AllCheckOpen(); }
            finally { checkingOtherPopups = false; }
        }

        private void Build()
        {
            previews = new ShopPreview(controller);
            page = ShopSkin.Box(transform, "Shop", 0, 0, Width, Height);
            shopControls = page.gameObject.AddComponent<CanvasGroup>();
            confirmation = gameObject.AddComponent<ShopSaleConfirmation>();
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(.5f, .5f);
            Resize();
            ShopSkin.Skin(page, "[Image]Bg", 0, 0, Width, Height);
            ShopSkin.Skin(page, "[Image]TotalFrame", 96, 27, 1728, 1026);
            ShopSkin.Skin(page, ShopSkin.TitleBand, 179, 65, 396, 63);
            ShopSkin.Label(page, ShopText.Get("Title"), 194, 65, 360, 63, 44, ShopSkin.Gold, TextAlignmentOptions.MidlineLeft);
            bool hasSymbols = ShopEconomy.ForSale(true).Any();
            buyTab = AddTab(Tab.Buy, hasSymbols ? 601 : 649, hasSymbols ? 145 : 190, out buyUnderline);
            if (hasSymbols) symbolTab = AddTab(Tab.BattleSymbols, 754, 228, out symbolUnderline);
            sellTab = AddTab(Tab.Sell, hasSymbols ? 990 : 846, hasSymbols ? 145 : 190, out sellUnderline);
            float balanceLeft = hasSymbols ? 1158 : 1060;
            balance = ShopSkin.Label(page, "", balanceLeft, 66, 1515 - balanceLeft, 62, 32, ShopSkin.Gold, TextAlignmentOptions.MidlineRight);
            ShopSkin.Action(page, "Close", ShopText.Get("Back"), 1550, 68, 168, 56, Close, out _);
            BuildShelves();
            chosen = ShopSkin.Label(page, "", 213, 923, 930, 43, 27, ShopSkin.Paper, TextAlignmentOptions.MidlineLeft);
            message = ShopSkin.Label(page, "", 213, 962, 1170, 43, 22, ShopSkin.Gold, TextAlignmentOptions.MidlineLeft);
            commit = ShopSkin.Action(page, "ConfirmTrade", "", 1322, 916, 390, 48, Trade, out commitLabel);
            notifyPoints = ShopSkin.Action(page, "NotifyReceptionPoints", NotificationLabel, 1322, 966, 390, 44,
                ToggleNotification, out notifyLabel);
            quantity = ShopQuantity.Create(page, () => { message.text = ""; UpdateSelection(); });
            search = ShopSearch.Create(page, 203, 129, ShelfWidth, 50, () => ApplyFilter(true));
            source = ShopSourceFilter.Create(page, () => ApplyFilter(true));
            search.ResetSource = source.ResetSource;
            sellMatching = ShopSkin.Action(page, "SellMatching", ShopText.Get("SellMatching"), 1322, 966, 390, 44,
                AskToSellMatching, out _);
            sellMatching.gameObject.SetActive(false);
            Refresh(true);
            if (UIControlManager.isControllerInput) buyTab.Select();
        }

        private static string NotificationLabel => ShopText.Get(ShopSettings.NotifyReceptionPoints ? "NotifyOn" : "NotifyOff");

        private void ToggleNotification()
        {
            if (ShopSettings.ToggleNotification()) notifyLabel.text = NotificationLabel;
            else message.text = ShopText.Get("SettingsFailed");
        }

        private void BuildShelves()
        {
            var viewport = ShopSkin.Box(page, "Shelves", 203, ShelfTop, ShelfWidth, ShelfHeight);
            content = ShopSkin.Box(viewport, "Stock", 0, 0, ShelfWidth, ShelfHeight);
            var track = ShopSkin.Box(page, "Scroll", 1716, ShelfTop + 4, 13, ShelfHeight - 8);
            scroll = ShopSkin.VerticalScroll(viewport, content, track);
            scroll.onValueChanged.AddListener(_ => DrawVisible());
            empty = ShopSkin.Label(page, "", 290, 420, 1330, 120, 30, ShopSkin.Paper);
        }

        private Button AddTab(Tab target, float x, float width, out Image line)
        {
            string name = target.ToString();
            var button = ShopSkin.Action(page, name, ShopText.Get(name), x, 69, width, 54, () => ChangeTab(target), out _);
            line = ShopSkin.Skin(page, ShopSkin.ShelfLine, x + 12, 124, width - 26, 4);
            return button;
        }

        private void ChangeTab(Tab target)
        {
            if (target == tab) return;
            confirmation.Cancel();
            source.Close(false);
            tab = target;
            quantity.gameObject.SetActive(selling);
            source.gameObject.SetActive(selling || symbols);
            sellMatching.gameObject.SetActive(selling);
            notifyPoints.gameObject.SetActive(!selling);
            chosen.rectTransform.sizeDelta = new Vector2(selling ? 649 : 930, 43);
            message.rectTransform.sizeDelta = new Vector2(selling ? 1090 : 1170, 43);
            Refresh(true);
        }

        private void Refresh(bool resetScroll, LorId selectedOfferId = null)
        {
            stock = (selling ? ShopEconomy.Sellable() : ShopEconomy.ForSale(symbols)).ToList();
            if (selling || symbols) source.SetStock(stock, symbols);
            ApplyFilter(resetScroll, selectedOfferId);
        }

        private void ApplyFilter(bool resetScroll, LorId selectedOfferId = null)
        {
            confirmation.Cancel();
            search.SetSourceFilter(selling || symbols, source.Active, symbols);
            float offset = resetScroll ? 0 : content.anchoredPosition.y;
            quantity.ResetAmount(0);
            message.text = "";
            ClearTip();
            foreach (var tile in tiles.Values) ShopSkin.Retire(tile.gameObject);
            tiles.Clear();
            firstRow = -1;
            items = search.IsActive || ((selling || symbols) && source.Active) ? stock.Where(MatchesFilters).ToList() : stock;
            selection = selectedOfferId == null ? null : items.Find(item => item.Offer?.OfferId == selectedOfferId);
            sellMatching.interactable = selling && ShopSave.Readable && items.Count > 0;
            float height = Mathf.Max(ShelfHeight, ((items.Count + Columns - 1) / Columns) * RowHeight);
            content.sizeDelta = new Vector2(ShelfWidth, height);
            scroll.StopMovement();
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(offset, 0, height - ShelfHeight));
            empty.text = items.Count > 0 ? "" : ShopText.Get(stock.Count > 0 ? "NoMatches" :
                selling ? "NoPagesToSell" : "NoProducts");
            buyUnderline.enabled = tab == Tab.Buy;
            if (symbolUnderline) symbolUnderline.enabled = symbols;
            sellUnderline.enabled = selling;
            balance.text = ShopSave.Readable ? ShopText.Get("Balance", ShopEconomy.Balance) : "";
            UpdateSelection();
            DrawVisible();
        }

        private bool MatchesFilters(ShopItem item) => (tab == Tab.Buy || source.Matches(item)) && search.Matches(item);

        // Only the visible shelves and one entering row carry native Unity card prefabs.
        private void DrawVisible()
        {
            int row = Mathf.Max(0, Mathf.FloorToInt(content.anchoredPosition.y / RowHeight));
            if (row != firstRow)
            {
                firstRow = row;
                int start = row * Columns;
                int end = Mathf.Min(items.Count, start + (VisibleRows + 1) * Columns);
                foreach (var idx in tiles.Keys.Where(idx => idx < start || idx >= end).ToArray())
                {
                    var old = tiles[idx];
                    if (hovered == old) ClearTip();
                    ShopSkin.Retire(old.gameObject);
                    tiles.Remove(idx);
                }
                for (int idx = start; idx < end; idx++)
                    if (!tiles.ContainsKey(idx)) AddTile(idx);
            }
            if (hovered && tip) PositionTip(hovered);
        }

        private void AddTile(int index)
        {
            var item = items[index];
            var rect = ShopSkin.Box(content, "Item " + index, (index % Columns) * CellWidth, (index / Columns) * RowHeight, CellWidth, RowHeight);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var tile = rect.gameObject.AddComponent<ShopTile>();
            tiles.Add(index, tile);
            tile.Owner = this;
            tile.Index = index;
            tile.SaleLocked = !selling && (item.IsSaleLocked || (symbols && item.Count != 0));
            tile.targetGraphic = hit;
            tile.onClick.AddListener(() => Pick(tile));
            var front = ShopSkin.Box(rect, "Face", (CellWidth - FaceWidth) * .5f, 8, FaceWidth, FaceHeight);
            previews.Render(front, item, false);
            var price = ShopSkin.Skin(rect, ShopSkin.ButtonFrame, 54, PriceTop, CellWidth - 108, 50);
            tile.PriceColor = tile.SaleLocked ? (Color)new Color32(106, 106, 106, 255)
                : !selling && item.Price > ShopEconomy.Balance ? (Color)new Color32(163, 129, 106, 255) : ShopSkin.Gold;
            price.color = tile.PriceColor;
            tile.PriceFrame = price;
            string priceText = ShopText.Get("Price", item.Price);
            if (symbols && item.Count != 0)
                ShopSkin.Label(rect, ShopText.Get("SymbolUnlocked"), 65, PriceTop + 2, CellWidth - 130, 46, 26, ShopSkin.Paper);
            else if (item.Offer?.RemainingPurchases is int remaining)
            {
                ShopSkin.Label(rect, priceText, 60, PriceTop + 1, CellWidth - 120, 27, 24, ShopSkin.Paper);
                string stockText = remaining == 0 ? ShopText.Get("SoldOut") : ShopText.Get("RemainingStock", symbols ? 1 : remaining);
                ShopSkin.Label(rect, stockText, 60, PriceTop + 26, CellWidth - 120, 22, 18, ShopSkin.Paper);
            }
            else ShopSkin.Label(rect, priceText, 65, PriceTop + 2, CellWidth - 130, 46, 29, ShopSkin.Paper);
            if (!symbols && item.Count > 0)
            {
                float width = item.Count >= 1000 ? 112 : 65;
                ShopSkin.Label(rect, ShopText.Get("Quantity", item.Count), CellWidth - width - 4, PriceTop - 34,
                    width, 32, 20, ShopSkin.Paper);
            }
            ShopSkin.Skin(rect, ShopSkin.ShelfLine, 0, RowHeight - 6, CellWidth, 5);
            if (tile.SaleLocked) ShopLockedAppearance.Apply(rect);
            tile.Mark(ReferenceEquals(item, selection));
        }

        private void Pick(ShopTile tile)
        {
            var item = items[tile.Index];
            if (selling && !ReferenceEquals(selection, item))
                quantity.ResetAmount(ShopSave.Readable ? ShopEconomy.SellLimit(item) : 0);
            selection = item;
            message.text = "";
            UpdateSelection();
            if (UIControlManager.isControllerInput && commit.interactable) commit.Select();
        }

        private void UpdateSelection()
        {
            chosen.text = selection == null
                ? ShopText.Get(selling ? "SelectSale" : symbols ? "SymbolHint" : "SelectPurchase")
                : NameAndPrice(selection);
            commitLabel.text = symbols ? ShopText.Get("UnlockSymbol") : !selling ? ShopText.Get("BuyOne") : selection != null && quantity.Valid
                ? ShopText.Get("SellFor", (long)selection.Price * quantity.Amount) : ShopText.Get("Sell");
            string buyError = !selling && selection != null ? ShopEconomy.BuyError(selection, out _) : null;
            commit.interactable = ShopSave.Readable && selection != null && (selling ? quantity.Valid : buyError == null);
            commitLabel.alpha = commit.interactable ? 1f : .48f;
            if (!ShopSave.Readable) message.text = ShopText.Get("SaveUnavailable");
            else if (selection != null && !commit.interactable)
            {
                if (selling) message.text = quantity.Limit > 0 ? ShopText.Get("SaleAmountRange", quantity.Limit)
                    : ShopText.Get("UnavailableForTrade");
                else message.text = buyError;
            }
            ShopTile selectedTile = null;
            foreach (var entry in tiles)
            {
                bool selected = ReferenceEquals(items[entry.Key], selection);
                entry.Value.Mark(selected);
                if (selected) selectedTile = entry.Value;
            }
            if (selling) quantity.ConnectNavigation(commit, selectedTile, sellMatching);
            else commit.navigation = new Navigation { mode = Navigation.Mode.Automatic };
        }

        private static string NameAndPrice(ShopItem item) => ShopText.Get("NameAndPrice", ShopPreview.NameOf(item), item.Price);

        private void Trade()
        {
            if (confirmation.Pending) return;
            var item = selection;
            if (item == null || (selling && !quantity.Valid)) return;
            int amount = selling ? quantity.Amount : 1;
            string result;
            bool ok = selling ? ShopEconomy.TrySell(item, amount, out result) : ShopEconomy.TryBuy(item, out result);
            Refresh(false, item.Offer?.OfferId);
            if (!ok) message.text = result;
            else if (selling) message.text = ShopText.Get("SoldAmount", ShopPreview.NameOf(item), amount, (long)item.Price * amount);
            else if (symbols) message.text = ShopText.Get("SymbolPurchased", ShopPreview.NameOf(item));
            else if (selection != null && !commit.interactable) message.text = ShopText.Get("PurchasedLast", message.text);
            else message.text = ShopText.Get("Purchased", NameAndPrice(item));
            if (ok) UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
            if (!UIControlManager.isControllerInput) return;
            if (selling) sellTab.Select();
            else if (commit.interactable) commit.Select();
            else
            {
                int index = items.IndexOf(selection);
                float center = (index / Columns + .5f) * RowHeight - content.anchoredPosition.y;
                if (center >= 0 && center <= ShelfHeight && tiles.TryGetValue(index, out var tile)) tile.Select();
                else (symbols ? symbolTab : buyTab).Select();
            }
        }

        private void AskToSellMatching()
        {
            if (!selling || session == 0 || confirmation.Pending || UIAlarmPopup.instance.IsOpened()) return;
            if (!ShopEconomy.TryQuoteBulkSale(items, MatchesFilters, out var quote, out var error))
            {
                Refresh(false);
                message.text = error;
                return;
            }
            int token = session;
            ClearTip();
            string prompt = ShopText.Get("BulkSaleConfirm", quote.TotalCount, quote.TotalPP);
            shopControls.Disable();
            bool shown = confirmation.Show(prompt, yes => FinishBulkSale(quote, token, yes));
            if (!shown) FinishBulkSale(quote, token, false);
        }

        private void FinishBulkSale(BulkSaleQuote quote, int token, bool yes)
        {
            if (!yes || !this || !isActiveAndEnabled || current != this || session != token || !selling)
            {
                ShopEconomy.CancelBulkSale(quote);
                if (!this || !isActiveAndEnabled || current != this || session != token) return;
            }
            shopControls.Enable();
            if (yes && selling)
            {
                bool sold = ShopEconomy.TryConfirmBulkSale(quote, out var error);
                Refresh(false);
                message.text = sold ? ShopText.Get("BulkSaleComplete", quote.TotalCount, quote.TotalPP) : error;
            }
            if (UIControlManager.isControllerInput)
                (sellMatching.interactable ? sellMatching : sellTab).Select();
        }

        internal void Hover(ShopTile tile, bool entering, PointerEventData pointer = null)
        {
            if (!entering)
            {
                if (hovered == tile) ClearTip();
                return;
            }
            if (hovered == tile && (tip || accessoryTip)) return;
            ClearTip();
            hovered = tile;
            var item = items[tile.Index];
            if (item.Kind == ShopKind.Accessory)
            {
                accessoryTip = AccessoryHoverPopup.Show((RectTransform)tile.transform, item.Accessory, pointer,
                    "BEPLibraryShop.ShopDetail");
                return;
            }
            bool key = item.Kind == ShopKind.KeyPage;
            tip = ShopSkin.Box(page, "HoverDetails", 0, 0, key ? 475 : 660, key ? 805 : 330);
            previews.Render(tip, item, true);
            PositionTip(tile);
        }

        private void PositionTip(ShopTile tile)
        {
            var rect = (RectTransform)tile.transform;
            var center = (Vector2)page.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
            float x = center.x - page.rect.xMin;
            float y = page.rect.yMax - center.y;
            float w = tip.rect.width, h = tip.rect.height;
            x = x + CellWidth / 2 + w < Width - 55 ? x + CellWidth / 2 : x - CellWidth / 2 - w;
            tip.anchoredPosition = new Vector2(Mathf.Clamp(x, 24, Width - w - 24), -Mathf.Clamp(y - h / 2, 75, 1000 - h));
        }

        private void ClearTip()
        {
            if (accessoryTip) accessoryTip.Hide();
            accessoryTip = null;
            if (tip) ShopSkin.Retire(tip.gameObject);
            hovered = null;
            tip = null;
        }

        internal bool FocusNeighbor(int index, MoveDirection direction)
        {
            int next;
            switch (direction)
            {
                case MoveDirection.Up: next = index - Columns; break;
                case MoveDirection.Down: next = index + Columns; break;
                case MoveDirection.Left: next = index - 1; break;
                case MoveDirection.Right: next = index + 1; break;
                default: return false;
            }
            if (next < 0 || next >= items.Count) return false;
            float top = (next / Columns) * RowHeight;
            float offset = Mathf.Clamp(content.anchoredPosition.y, top + RowHeight - ShelfHeight, top);
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(offset, 0, content.rect.height - ShelfHeight));
            DrawVisible();
            tiles[next].Select();
            return true;
        }

        private void Resize()
        {
            if (!page) return;
            var size = ((RectTransform)transform).rect.size;
            float scale = Mathf.Min(size.x / Width, size.y / Height);
            if (scale > 0) page.localScale = new Vector3(scale, scale, 1);
        }

        private void OnRectTransformDimensionsChange() => Resize();

        public override void Close()
        {
            if (!EndSession(false)) return;
            Release(true);
        }

        private bool EndSession(bool forced)
        {
            if (session == 0) return true;
            bool saved = ShopEconomy.CloseSession(session, out var error, forced);
            if (saved || forced) session = 0;
            if (!saved && message) message.text = forced ? error : ShopText.Get("CloseSaveFailed");
            return saved;
        }

        private void PhaseChanged(UIPhase phase)
        {
            if (phase != UIPhase.Sephirah) Release(false);
        }

        private void Release(bool restoreFocus)
        {
            if (current != this) return;
            ClearTip();
            Unregister();
            if (restoreFocus)
            {
                base.Close();
                var events = EventSystem.current;
                if (events && !events.alreadySelecting && previousSelection && previousSelection.activeInHierarchy)
                    events.SetSelectedGameObject(previousSelection);
            }
            ShopSkin.Retire(gameObject);
        }

        private void Unregister()
        {
            EndSession(true);
            current = null;
            if (controller)
            {
                LibraryCardPreviewTiming.ShopClosed(controller);
                controller.PhaseEnterEvent -= PhaseChanged;
                LibraryPopups(controller) = Array.FindAll(LibraryPopups(controller), popup => !ReferenceEquals(popup, this));
            }
        }

        private void OnDestroy()
        {
            if (current == this) Unregister();
            if (accessoryTip) accessoryTip.Hide();
        }

        [HarmonyPatch(typeof(UIPopupWindowManager), nameof(UIPopupWindowManager.OnESC))]
        private static class ShopBack
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(UIPopupWindowManager __instance)
            {
                if (!IsOpen) return true;
                if (current.confirmation != null && current.confirmation.Pending)
                {
                    UIAlarmPopup.instance.OnNoButton();
                    return false;
                }
                if (__instance.AllCheckOpen() || current.HasOtherLibraryPopup()) return true;
                if (current.source != null && current.source.IsOpen) { current.source.Close(true); return false; }
                if (current.search != null && current.search.ConsumeEscape()) return false;
                if (current.quantity != null && current.quantity.ConsumeEscape()) return false;
                current.Close();
                return false;
            }
        }
    }

    internal sealed class ShopTile : Button
    {
        internal ShopWindow Owner;
        internal int Index;
        internal bool SaleLocked;
        internal Image PriceFrame;
        internal Color PriceColor;
        private bool selected, pointed, focused;
        internal void Mark(bool value)
        {
            selected = value;
            if (!PriceFrame) return;
            bool highlight = selected || pointed || (SaleLocked && focused);
            PriceFrame.color = highlight ? (SaleLocked ? (Color)new Color32(178, 178, 178, 255) : Color.white)
                : PriceColor;
        }
        public override void OnPointerEnter(PointerEventData data)
        {
            base.OnPointerEnter(data);
            pointed = true;
            Mark(selected);
            Owner.Hover(this, true, data);
        }
        public override void OnPointerExit(PointerEventData data)
        {
            base.OnPointerExit(data);
            pointed = false;
            Mark(selected);
            Owner.Hover(this, false);
        }
        public override void OnSelect(BaseEventData data)
        {
            base.OnSelect(data);
            if (UIControlManager.isControllerInput)
            {
                focused = true;
                Mark(selected);
                Owner.Hover(this, true);
            }
        }
        public override void OnDeselect(BaseEventData data)
        {
            base.OnDeselect(data);
            focused = false;
            Mark(selected);
            if (UIControlManager.isControllerInput) Owner.Hover(this, false);
        }
        public override void OnMove(AxisEventData data)
        {
            if (!Owner.FocusNeighbor(Index, data.moveDir)) base.OnMove(data);
        }
    }
}
