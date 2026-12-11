using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPExMenu
{
    internal sealed class ModManual : MonoBehaviour
    {
        internal static ModManual Current;
        internal UIManualTitleButton Tab;
        internal ManualReader Reader;
        private ScrollRect scroll;
        private List<ManualCategory> categories;
        private string language;
        private GameObject lastSelection;

        [HarmonyPatch(typeof(UIManualPopup), nameof(UIManualPopup.OpenManualButton))]
        private static class OpenPatch
        {
            private static void Postfix(UIManualPopup __instance)
            {
                Current = __instance.GetComponent<ModManual>() ?? __instance.gameObject.AddComponent<ModManual>();
                Current.Prepare(__instance);
            }
        }

        [HarmonyPatch(typeof(UIManualPopup), nameof(UIManualPopup.SetSelectedTitleButton))]
        private static class SelectTabPatch
        {
            // The stock method closes all tabs before checking whether the current one was clicked again.
            private static bool Prefix(UIManualTitleButton slot)
                => Current == null || slot == null || slot != Current.Tab || !slot.isSelected;
        }

        [HarmonyPatch(typeof(UIManualPopup), nameof(UIManualPopup.OnRTEvent))]
        private static class NextTabPatch
        {
            // The stock controller shortcut stops at the third tab.
            private static bool Prefix(UIManualPopup __instance)
            {
                if (Current == null || Current.Tab == null || __instance.currentid.titleid != Current.Tab.Id - 1) return true;
                __instance.SetSelectedTitleButton(Current.Tab);
                return false;
            }
        }

        [HarmonyPatch(typeof(UIManualContentPanel), nameof(UIManualContentPanel.ShowContents))]
        private static class ShowPatch
        {
            private static bool Prefix(UIManualContentPanel __instance, UIManualContentId ids)
            {
                if (Current == null || Current.Tab == null) return true;
                if (ids.titleid != Current.Tab.Id || ids.subtitleid < 1 || ids.subsubtitleid < 1)
                {
                    Current.Reader.Hide();
                    return true;
                }
                // Vanilla indexes its serialized array with these IDs. XML pages have their own content.
                foreach (var screen in __instance.currentManualContents) screen.gameObject.SetActive(false);
                __instance.currentManualContents.Clear();
                Current.Show(ids);
                return false;
            }
        }

        [HarmonyPatch(typeof(UIManualContentPanel), nameof(UIManualContentPanel.OnSubmit))]
        private static class SubmitPatch
        {
            private static bool Prefix()
            {
                if (Current == null || Current.Reader == null || !Current.Reader.isActiveAndEnabled) return true;
                Current.Reader.Turn(1);
                return false;
            }
        }

        private void Prepare(UIManualPopup popup)
        {
            var model = ManualCatalog.Categories();
            if (Tab != null && categories.SequenceEqual(model) && language == TextDataModel.CurrentLanguage) return;
            if (Tab != null)
            {
                popup.titleButtons.Remove(Tab);
                Remove(Tab.ob_content);
                Remove(Tab.gameObject);
                Remove(Reader.gameObject);
            }
            categories = model;
            language = TextDataModel.CurrentLanguage;

            var source = popup.titleButtons.Last();
            var sidebarTemplate = popup.titleButtons.SelectMany(t => t.buttons)
                .First(b => b.selectable != null && b.buttons.Count != 0 && b.buttons[0].selectable != null);
            Tab = Instantiate(source, source.transform.parent, false);
            Tab.name = "BEPManualTab";
            Tab.Id = popup.titleButtons.Count + 1;
            Tab.buttons.Clear();
            Tab.currentSelectedButton = null;
            Tab.panel = popup;
            var rect = (RectTransform)Tab.transform;
            var preceding = (RectTransform)popup.titleButtons[popup.titleButtons.Count - 2].transform;
            rect.anchoredPosition += rect.anchoredPosition - preceding.anchoredPosition;
            SetCaption(Tab, "B.E.P Mods");

            scroll = MakeSidebar((RectTransform)sidebarTemplate.transform.parent);
            Tab.ob_content = scroll.gameObject;
            for (int i = 0; i < categories.Count; i++)
                AddCategory(sidebarTemplate, categories[i], i + 1);
            // Vanilla expects at least one category when the user selects a tab.
            if (categories.Count == 0) AddCategory(sidebarTemplate, null, 1);
            LinkRows();
            Tab.SetSelected(false);
            popup.titleButtons.Add(Tab);

            var screen = UIManualContentPanel.instance.ManualContentData[0].subtitles[0].ContentList[0];
            Reader = ManualReader.Create(screen, Tab.txt_Title);
        }

        private static void SetCaption(UIManualButtonSlot slot, string title)
        {
            var localizer = slot.txt_Title.GetComponent<UITextDataLoader>();
            if (localizer != null) localizer.key = string.Empty;
            slot.txt_Title.richText = false;
            slot.txt_Title.enableAutoSizing = true;
            slot.txt_Title.text = title;
        }

        private static ScrollRect MakeSidebar(RectTransform template)
        {
            var viewport = ManualReader.CopyRect(template, template.parent, "BEPManualSidebar");
            viewport.anchoredPosition += new Vector2(-22, 15);
            viewport.sizeDelta += new Vector2(22, -100);
            viewport.gameObject.SetActive(false);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            var scroller = viewport.gameObject.AddComponent<ScrollRect>();
            scroller.viewport = viewport;
            scroller.horizontal = false;
            scroller.movementType = ScrollRect.MovementType.Clamped;
            scroller.scrollSensitivity = 48f;

            var content = ManualReader.NewRect(viewport, "Categories");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = content.pivot = Vector2.one;
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(22, 0, 15, 12);
            layout.spacing = template.GetComponent<VerticalLayoutGroup>().spacing;
            layout.childControlHeight = layout.childControlWidth = false;
            layout.childForceExpandHeight = layout.childForceExpandWidth = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroller.content = content;
            return scroller;
        }

        private void AddCategory(UIManualSubtitleButton template, ManualCategory category, int id)
        {
            var group = Instantiate(template, scroll.content, false);
            group.name = "BEPManualCategory-" + id;
            group.panel = Tab;
            group.Id = id;
            group.currentSelectedButton = null;
            SetCaption(group, category?.Title ?? "B.E.P Mods");
            var rows = group.buttons[0].transform.parent;
            foreach (var old in group.buttons) Remove(old.gameObject);
            group.buttons.Clear();
            if (category != null)
            {
                foreach (var entry in category.Entries)
                {
                    var row = Instantiate(template.buttons[0], rows, false);
                    row.Id = group.buttons.Count + 1;
                    row.name = "BEPManualEntry-" + row.Id;
                    row.panel = group;
                    row.selectable.parentSelectable = group.selectable;
                    row.selectable.ChildSelectable = null;
                    SetCaption(row, entry.Title);
                    row.SetSelected(false);
                    row.gameObject.SetActive(true);
                    group.buttons.Add(row);
                }
            }
            group.selectable.ChildSelectable = group.buttons.FirstOrDefault()?.selectable;
            group.SetSelected(false);
            group.gameObject.SetActive(true);
            Tab.buttons.Add(group);
        }

        private void LinkRows()
        {
            var all = new List<UICustomSelectable>();
            foreach (var group in Tab.buttons)
            {
                all.Add(group.selectable);
                all.AddRange(group.buttons.Select(row => row.selectable));
            }
            for (int i = 0; i < all.Count; i++)
            {
                var select = all[i];
                select.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? all[i - 1] : null,
                    selectOnDown = i + 1 < all.Count ? all[i + 1] : null };
                // EventTrigger consumes scroll and move events on the native selectable.
                var trigger = select.GetComponent<EventTrigger>();
                var wheel = new EventTrigger.Entry { eventID = EventTriggerType.Scroll };
                wheel.callback.AddListener(data => scroll.OnScroll((PointerEventData)data));
                trigger.triggers.Add(wheel);
                var move = new EventTrigger.Entry { eventID = EventTriggerType.Move };
                move.callback.AddListener(data => {
                    var direction = ((AxisEventData)data).moveDir;
                    if (direction == MoveDirection.Right) Reader.Turn(1);
                    if (direction == MoveDirection.Left) Reader.Turn(-1);
                });
                trigger.triggers.Add(move);
            }
        }

        private void Show(UIManualContentId ids)
        {
            var entry = categories.Count == 0 ? null : categories[ids.subtitleid - 1].Entries[ids.subsubtitleid - 1];
            Reader.Open(entry);
            UISoundManager.instance.PlayEffectSound(UISoundType.Card_Over);
        }

        private void LateUpdate()
        {
            if (Tab == null || !Tab.isSelected || EventSystem.current == null) return;
            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected == lastSelection) return;
            lastSelection = selected;
            if (!UIControlManager.isControllerInput || selected == null || !selected.transform.IsChildOf(scroll.content)) return;
            Canvas.ForceUpdateCanvases();
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, selected.transform);
            var view = scroll.viewport.rect;
            float offset = bounds.max.y > view.yMax ? view.yMax - bounds.max.y :
                bounds.min.y < view.yMin ? view.yMin - bounds.min.y : 0;
            scroll.content.anchoredPosition += new Vector2(0, offset);
        }

        private static void Remove(GameObject obj)
        {
            obj.SetActive(false);
            Destroy(obj);
        }
    }
}
