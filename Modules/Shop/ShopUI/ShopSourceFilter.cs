using System;
using System.Collections.Generic;
using System.Linq;
using Mod;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPLibraryShop
{
    internal sealed class ShopSourceFilter : MonoBehaviour
    {
        private const int PageSize = 8;
        private RectTransform page, menu;
        private Button trigger;
        private TextMeshProUGUI caption;
        private Action changed;
        private List<string> packages;
        private Dictionary<string, string> names;
        private string selected, otherSelection;
        private bool symbols;
        private int first;

        internal bool Active => selected != null;
        internal bool IsOpen => menu != null;
        internal bool Matches(ShopItem item) => selected == null || selected == (item.Id.packageId ?? "");

        internal static ShopSourceFilter Create(RectTransform page, Action changed)
        {
            ShopSourceFilter filter = null;
            var button = ShopSkin.Action(page, "SourceFilter", "", 203, 131, 320, 46, () => filter.Toggle(), out var caption);
            filter = button.gameObject.AddComponent<ShopSourceFilter>();
            filter.page = page;
            filter.trigger = button;
            filter.caption = caption;
            filter.changed = changed;
            caption.enableWordWrapping = false;
            filter.UpdateCaption();
            button.gameObject.SetActive(false);
            return filter;
        }

        internal void SetStock(List<ShopItem> stock, bool battleSymbols)
        {
            // The sale list and the symbol list each remember their own source.
            if (symbols != battleSymbols)
            {
                (selected, otherSelection) = (otherSelection, selected);
                symbols = battleSymbols;
            }
            if (names == null)
            {
                names = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var mod in Singleton<ModContentManager>.Instance.GetAllMods())
                {
                    var info = mod.invInfo?.workshopInfo;
                    if (mod.activated && !string.IsNullOrEmpty(info?.uniqueId) && !string.IsNullOrWhiteSpace(info.title))
                        names[info.uniqueId] = info.title.Trim();
                }
                foreach (var duplicate in names.GroupBy(entry => entry.Value, StringComparer.CurrentCultureIgnoreCase)
                    .Where(group => group.Count() > 1).SelectMany(group => group).ToArray())
                    names[duplicate.Key] = duplicate.Value + " (" + duplicate.Key + ")";
            }
            var ids = new HashSet<string>(stock.Select(item => item.Id.packageId), StringComparer.Ordinal);
            if (selected != null) ids.Add(selected); // A depleted package stays selected until the player changes it.
            packages = new List<string> { null };
            if (!symbols || ids.Contains("")) packages.Add("");
            packages.AddRange(ids.Where(id => !string.IsNullOrEmpty(id)).OrderBy(NameOf, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(id => id, StringComparer.Ordinal));
            UpdateCaption();
        }

        private string NameOf(string id)
        {
            if (id == null) return ShopText.Get("SourceAll");
            if (id == Entry.PackageId) return ShopText.Get("Title");
            if (id.Length == 0) return ShopText.Get("SourceOrigin");
            return names != null && names.TryGetValue(id, out var title) ? title : id;
        }

        private void UpdateCaption() => caption.text = ShopText.Get("SourceCaption", NameOf(selected));

        internal void ResetSource()
        {
            selected = null;
            Close(false);
            UpdateCaption();
        }

        private void Toggle()
        {
            if (IsOpen) { Close(true); return; }
            first = Math.Max(0, packages.IndexOf(selected)) / PageSize * PageSize;
            DrawMenu();
        }

        private void DrawMenu()
        {
            Close(false);
            menu = ShopSkin.Box(page, "BEPLibraryShop.SourceMenu", 0, 0, 1920, 1080);
            menu.gameObject.AddComponent<Image>().color = Color.clear;
            var dismiss = menu.gameObject.AddComponent<Button>();
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(() => Close(true));
            var scroll = menu.gameObject.AddComponent<ShopSourceMenuInput>();
            scroll.Turn = Turn;
            scroll.Cancel = () => Close(true);
            int count = Math.Min(PageSize, packages.Count - first);
            bool paged = packages.Count > PageSize;
            const float width = 515, rowHeight = 49;
            float height = 12 + (count + (paged ? 1 : 0)) * rowHeight;
            var options = ShopSkin.Box(menu, "Options", 203, 179, width, height);
            options.gameObject.AddComponent<Image>().color = new Color32(17, 14, 11, 255);
            ShopSkin.Skin(options, ShopSkin.PanelFrame, 0, 0, width, height);
            var buttons = new List<Button>();
            Button focus = null;
            for (int i = 0; i < count; i++)
            {
                var id = packages[first + i];
                string name = id == null ? "All" : id.Length == 0 ? "Origin" : "Package " + id;
                var button = ShopSkin.Action(options, name, NameOf(id), 8, 5 + i * rowHeight, width - 16, rowHeight - 2,
                    () => { selected = id; UpdateCaption(); Close(true); changed(); }, out var text);
                text.enableWordWrapping = false;
                if (selected == id) { text.color = ShopSkin.Gold; focus = button; }
                buttons.Add(button);
            }
            if (paged)
            {
                float y = 5 + count * rowHeight;
                var prev = ShopSkin.Action(options, "Previous", "<", 10, y, 100, rowHeight - 2, () => Turn(-1), out _);
                var next = ShopSkin.Action(options, "Next", ">", width - 110, y, 100, rowHeight - 2, () => Turn(1), out _);
                prev.interactable = first > 0;
                next.interactable = first + PageSize < packages.Count;
                ShopSkin.Label(options, (first / PageSize + 1) + " / " + ((packages.Count + PageSize - 1) / PageSize),
                    118, y, width - 236, rowHeight, 24, ShopSkin.Paper);
                if (prev.interactable) buttons.Add(prev);
                if (next.interactable) buttons.Add(next);
            }
            for (int i = 0; i < buttons.Count; i++)
            {
                var before = buttons[(i + buttons.Count - 1) % buttons.Count];
                var after = buttons[(i + 1) % buttons.Count];
                buttons[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = before, selectOnDown = after, selectOnLeft = before, selectOnRight = after };
                var relay = buttons[i].gameObject.AddComponent<ShopSourceMenuInput>();
                relay.Cancel = scroll.Cancel;
                relay.Turn = scroll.Turn;
            }
            (focus ?? buttons[0]).Select();
        }

        private void Turn(int direction)
        {
            int next = Mathf.Clamp(first + Math.Sign(direction) * PageSize, 0, (packages.Count - 1) / PageSize * PageSize);
            if (next == first) return;
            first = next;
            DrawMenu();
        }

        internal void Close(bool restoreFocus)
        {
            if (!menu) return;
            ShopSkin.Retire(menu.gameObject);
            menu = null;
            if (restoreFocus && trigger && trigger.isActiveAndEnabled) trigger.Select();
        }

        private void OnDisable() => Close(false);
    }

    internal sealed class ShopSourceMenuInput : MonoBehaviour, IScrollHandler, ICancelHandler
    {
        internal Action<int> Turn;
        internal Action Cancel;
        public void OnScroll(PointerEventData data)
        {
            if (data.scrollDelta.y == 0) return;
            Turn(data.scrollDelta.y > 0 ? -1 : 1);
        }
        public void OnCancel(BaseEventData data) { Cancel(); data.Use(); }
    }
}
