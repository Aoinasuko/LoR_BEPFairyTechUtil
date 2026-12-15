using System;
using System.Collections.Generic;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.PageExplorationBattle
{
    // Key pages have a native grade filter but no search box. Reuse the space occupied by
    // the attribution tabs, leaving the grade filter and the scrolling list in place.
    internal static class CoreSearch
    {
        private static readonly List<GameObject> hiddenTabs = new List<GameObject>();
        private static TMP_InputField input;
        private static string query = "";
        internal static bool IsFiltered => query.Length > 0;

        internal static void Close()
        {
            query = "";
            if (input)
            {
                input.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(input.gameObject);
                input = null;
            }
            foreach (var tab in hiddenTabs)
                if (tab) tab.SetActive(true);
            hiddenTabs.Clear();
        }

        [HarmonyPatch(typeof(UIEquipPageInventoryPanel), nameof(UIEquipPageInventoryPanel.OnClose))]
        private static class RemoveField
        {
            private static void Postfix() => Close();
        }

        [HarmonyPatch(typeof(UIEquipPageScrollList), nameof(UIEquipPageScrollList.OpenInit))]
        private static class AddField
        {
            private static readonly AccessTools.FieldRef<UIBookListSortPanel, UICustomTabsController> FilterTabs =
                typeof(UIBookListSortPanel).FieldRefAccess<UICustomTabsController>("bookListFilterTabsController");

            private static void Postfix(UIBookListSortPanel ___bookSortFilter)
            {
                if (!Exploration.Active) return;
                Close();
                var tabs = FilterTabs(___bookSortFilter).CustomTabs;
                var parent = (RectTransform)tabs[0].transform.parent;
                foreach (var tab in tabs)
                    if (tab && tab.gameObject.activeSelf) hiddenTabs.Add(tab.gameObject);
                var rect = ExplorationUI.Box(parent, "Exploration Key Page Search", 0, -2, parent.rect.width - 8, 34);
                rect.gameObject.SetActive(false);
                rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                CreateInput(rect, tabs[0].TabName);
                foreach (var tab in hiddenTabs) tab.SetActive(false);
                rect.gameObject.SetActive(true);
            }
        }

        private static void CreateInput(RectTransform rect, TextMeshProUGUI source)
        {
            float w = rect.rect.width, h = rect.rect.height;
            var background = rect.gameObject.AddComponent<Image>();
            background.color = new Color32(19, 16, 15, 240);
            var line = ExplorationUI.Box(rect, "Line", 0, -h * .5f, w, 2).gameObject.AddComponent<Image>();
            line.color = UIColorManager.Manager.GetUIColor(UIColor.Default);
            line.raycastTarget = false;
            var viewport = ExplorationUI.Box(rect, "Viewport", 0, 0, w - 24, h - 4);
            viewport.gameObject.AddComponent<RectMask2D>();
            var label = Label(viewport, source);
            var hint = Label(viewport, source);
            hint.text = ExplorationUI.Text("コアページ名・パッシブを検索", "Search key pages and passives");
            hint.color = line.color;
            hint.enableAutoSizing = true;
            hint.fontSizeMin = 14;
            hint.fontSizeMax = 21;
            input = rect.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = viewport;
            input.textComponent = label;
            input.targetGraphic = background;
            input.fontAsset = label.font;
            input.placeholder = hint;
            input.pointSize = 22;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            input.onValueChanged.AddListener(value =>
            {
                query = value.Trim();
                ExplorationUI.Refresh();
            });
        }

        private static TextMeshProUGUI Label(RectTransform parent, TextMeshProUGUI source)
        {
            var label = ExplorationUI.Box(parent, "Label", 0, 0, 0, 0).gameObject.AddComponent<TextMeshProUGUI>();
            label.rectTransform.sizeDelta = parent.rect.size;
            label.font = source.font;
            label.fontSharedMaterial = source.fontSharedMaterial;
            label.enableWordWrapping = false;
            label.richText = false;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            return label;
        }

        [HarmonyPatch(typeof(UIEquipPageScrollList), nameof(UIEquipPageScrollList.SetData))]
        private static class Search
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(ref List<BookModel> books)
            {
                if (Exploration.Active && IsFiltered) books = books.FindAll(Matches);
            }
        }

        private static bool Contains(string text) =>
            text != null && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool Matches(BookModel book)
        {
            if (Contains(book.GetName())) return true;
            foreach (var id in book.ClassInfo.EquipEffect.PassiveList)
            {
                var passive = Singleton<PassiveXmlList>.Instance.GetData(id);
                if (passive == null) continue;
                var info = new BookPassiveInfo { passive = passive };
                if (Contains(info.name) || Contains(info.desc)) return true;
            }
            return false;
        }
    }
}
