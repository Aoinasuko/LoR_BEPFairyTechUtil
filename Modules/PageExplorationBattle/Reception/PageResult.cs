using System;
using System.Collections.Generic;
using System.Linq;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BEPFTU.PageExplorationBattle
{
    // One receipt per attempted reception. Refreshing a panel or changing floors must
    // never hand out another copy of the rewards or repeat the PP transaction.
    internal sealed class PageResult : IDisposable
    {
        private static readonly AccessTools.FieldRef<UIDropPageList, List<UIGachaSlot>> ResultSlots =
            typeof(UIDropPageList).FieldRefAccess<List<UIGachaSlot>>("_gachaSlotList");
        private readonly List<BookDropResult> rewards = new List<BookDropResult>();
        private readonly string message;
        private Action restoreTitle;
        private List<UIGachaSlot> slots;
        private int originalCount;

        internal PageResult(bool victory)
        {
            if (!victory)
            {
                message = "獲得したページはありません。";
                return;
            }
            try
            {
                List<string> summary = Exploration.Win(rewards);
                summary.Insert(0, "獲得したページ");
                message = string.Join("\n", summary);
            }
            catch (Exception error)
            {
                Debug.LogError("[BEPFTU.PageExplorationBattle] " + error);
                rewards.Clear();
                message = "報酬の受け取りに失敗しました。";
            }
        }

        internal void Show(GameObject titlePanel, RectTransform root, UIDropPageList list)
        {
            if (restoreTitle == null)
            {
                var loader = titlePanel.GetComponentsInChildren<UITextDataLoader>(true)
                    .First(x => x.key == "ui_battleresult_title_rewardbook");
                var label = loader.GetComponent<TextMeshProUGUI>();
                var panel = (RectTransform)titlePanel.transform;
                var panelSize = panel.sizeDelta;
                var textSize = label.rectTransform.sizeDelta;
                string key = loader.key;
                restoreTitle = () =>
                {
                    if (loader == null) return;
                    panel.sizeDelta = panelSize;
                    label.rectTransform.sizeDelta = textSize;
                    loader.key = key;
                    loader.SetText();
                };
                loader.key = string.Empty; // Start/OnEnable would otherwise restore the book heading.
                label.text = message;
                float extra = Mathf.Max(0, Mathf.Ceil(label.preferredHeight) - textSize.y);
                label.rectTransform.sizeDelta = textSize + Vector2.up * extra;
                panel.sizeDelta = panelSize + Vector2.up * extra;
            }

            root.gameObject.SetActive(rewards.Count != 0);
            if (rewards.Count == 0) return;
            list.gameObject.SetActive(true);
            // The native results grid only has 32 slots. Five guests can drop 50 pages.
            // Its normal grouping, stack counts, portraits and scroll behavior still apply.
            if (slots == null)
            {
                slots = ResultSlots(list);
                originalCount = slots.Count;
                var template = slots[0];
                int required = rewards.Select(page => page.id).Distinct().Count();
                if (required > slots.Count) DetachPreviews(template);
                while (slots.Count < required)
                    slots.Add(Object.Instantiate(template, template.transform.parent, false));
            }
            list.SetDropPageList(rewards);
            root.sizeDelta = new Vector2(root.sizeDelta.x, list.content.sizeDelta.y * list.content.localScale.y + 100f);
        }

        // The game re-parents its shared page tooltips under the last hovered slot
        // and leaves them there on pointer exit. Keep them out of clones and Destroy.
        private static void DetachPreviews(UIGachaSlot slot)
        {
            var preview = slot.GetComponentInChildren<UIDetailCardSlot>(true);
            var book = slot.GetComponentInChildren<UIEquipPageModelPreviewPanel>(true);
            if (preview == null && book == null) return;
            var popup = UIGachaResultPopup.Instance;
            if (preview != null) preview.transform.SetParent(popup.transform, false);
            if (book != null) book.transform.SetParent(popup.transform, false);
            popup.InitPopup();
        }

        public void Dispose()
        {
            restoreTitle?.Invoke();
            if (slots == null) return;
            for (int i = slots.Count - 1; i >= originalCount; i--)
            {
                if (slots[i] != null)
                {
                    DetachPreviews(slots[i]);
                    Object.Destroy(slots[i].gameObject);
                }
                slots.RemoveAt(i);
            }
        }
    }
}
