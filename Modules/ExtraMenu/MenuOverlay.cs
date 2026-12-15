using System;
using System.Collections.Generic;
using System.Linq;
using BEPFTU.Base;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BEPExMenu
{
    internal sealed class MenuOverlay : MonoBehaviour
    {
        private const int PageSize = 4;
        private static MenuOverlay current;
        internal static bool IsOpen => current != null && current.isActiveAndEnabled;
        internal static int LastClosedFrame { get; private set; } = -1;

        private List<MenuButton> buttons;
        private GameObject nativeLayout;
        private bool layoutWasVisible;
        private UICustomSelectablePanel focusPanel;
        private UICustomSelectable previousChild, focused;
        private GameObject previousSelection;
        private TextMeshProUGUI nativeText;
        private Image rowBackground, rowHighlight;
        private RectTransform controls;
        private int page;
        private int menuPage;
        private bool settings;
        private string settingsError;
        private int focusRow;
        private int navigationFrame;

        internal static void Open()
        {
            if (IsOpen) return;
            var manager = SingletonBehavior<UIPopupWindowManager>.Instance;
            if (manager == null || manager.AllCheckOpen()) return;
            var panel = (UIEscPanel)manager.popupPanels[(int)UIPopupType.Esc];
            var model = MenuCatalog.Buttons();
            var prior = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            // Use the real modal so other library controls observe the same pause and input state as Esc.
            manager.OpenUI(UIPopupType.Esc);
            try
            {
                var root = Box(panel.transform, "BepExMenuOverlay", 0, 0, 0, 0);
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                var blocker = root.gameObject.AddComponent<Image>();
                blocker.color = Color.clear;
                current = root.gameObject.AddComponent<MenuOverlay>();
                current.buttons = model;
                current.previousSelection = prior;
                current.Build(panel);
            }
            catch
            {
                manager.CloseUI(UIPopupType.Esc);
                throw;
            }
        }

        internal static void Close()
        {
            if (IsOpen) SingletonBehavior<UIPopupWindowManager>.Instance.CloseUI(UIPopupType.Esc);
        }

        private void Build(UIEscPanel panel)
        {
            navigationFrame = Time.frameCount;
            var template = panel.buttons[0];
            nativeText = template.GetComponentInChildren<TextMeshProUGUI>(true);
            rowBackground = template.transform.Find("[Image]Bg").GetComponent<Image>();
            rowHighlight = template.transform.Find("[Image]TitleFrame").GetComponent<Image>();
            focusPanel = template.selectable.FindSelectablePanel();
            if (focusPanel != null) previousChild = focusPanel.ChildSelectable;
            nativeLayout = template.transform.parent.gameObject;
            layoutWasVisible = nativeLayout.activeSelf;
            nativeLayout.SetActive(false);
            Draw();
        }

        // The stock manager can also close this panel itself (e.g. F1 opens the manual).
        private void OnDisable()
        {
            if (current != this) return;
            current = null;
            LastClosedFrame = Time.frameCount;
            if (focusPanel != null) focusPanel.ChildSelectable = previousChild;
            if (nativeLayout != null) nativeLayout.SetActive(layoutWasVisible);
            var events = EventSystem.current;
            if (events != null && !events.alreadySelecting)
                events.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
            // Destroy is deferred. A vanilla popup can reopen in this same frame.
            if (gameObject.activeSelf) gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void LateUpdate()
        {
            if (UI.UIController.Instance == null || UI.UIController.Instance.CurrentUIPhase != UIPhase.Sephirah)
            {
                Close();
                return;
            }
            // Clicking the backdrop clears Unity's selection. Keep navigation inside the modal.
            if (MenuLauncher.HasLibraryDialog) return;
            var events = EventSystem.current;
            if (focused != null && events != null && (events.currentSelectedGameObject == null ||
                !events.currentSelectedGameObject.transform.IsChildOf(transform))) Focus(focused);
            if (focused == null || events == null || navigationFrame == Time.frameCount) return;

            // The PC mouse configuration does not map arrows and Enter to UI navigation.
            // Let the input module finish first so a bound key or controller never acts twice.
            var nav = focused.navigation;
            if (Input.GetKeyDown(KeyCode.UpArrow)) Focus(nav.selectOnUp);
            else if (Input.GetKeyDown(KeyCode.DownArrow)) Focus(nav.selectOnDown);
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) Focus(nav.selectOnLeft);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) Focus(nav.selectOnRight);
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                focused.OnSubmit(new BaseEventData(events));
        }

        private void Draw()
        {
            if (controls != null)
            {
                controls.gameObject.SetActive(false);
                Destroy(controls.gameObject);
            }
            controls = Box(transform, "Buttons", 0, 0, 960, 640);
            var features = settings ? Features.Visible.ToList() : null;
            int total = settings ? features.Count : buttons.Count;
            int pages = Mathf.Max(1, (total + PageSize - 1) / PageSize);
            string title = ExText.Get(settings ? "FeatureSettings" : "Title");
            if (pages > 1) title += "   " + (page + 1) + " / " + pages;
            Label(controls, "Title", title, 0, 250, 860, 75, 43);

            if (settings)
                Label(controls, "Restart", settingsError ?? ExText.Get("Restart"), 0, 194, 860, 42, 24);
            var entries = new List<UICustomSelectable>();
            int start = page * PageSize;
            int count = Mathf.Min(PageSize, total - start);
            if (count == 0) Label(controls, "Empty", ExText.Get("Empty"), 0, 0, 800, 80, 33);
            for (int i = 0; i < count; i++)
            {
                float y = ((count - 1) * .5f - i) * 84;
                if (settings)
                {
                    var feature = features[start + i];
                    int row = i;
                    string name = (TextDataModel.CurrentLanguage == "jp" ? feature.Japanese : feature.English) ?? feature.Id;
                    if (feature.Required) name += "  (" + ExText.Get("Required") + ")";
                    var choice = Choice("Feature-" + feature.Id, name, 0, y, 820, 36, () =>
                    {
                        if (feature.Required) return;
                        try { Features.SetEnabled(feature.Id, !Features.IsEnabled(feature.Id)); settingsError = null; }
                        catch (Exception e) { Debug.LogError("[BEPFTU] " + e); settingsError = ExText.Get("SaveError"); }
                        focusRow = row;
                        Draw();
                    }, true, null, true);
                    DrawCheck(choice, Features.IsEnabled(feature.Id));
                    entries.Add(choice);
                    continue;
                }
                var item = buttons[start + i];
                entries.Add(Choice("Entry-" + (start + i), item.Label, 0, y, 750, 42, () =>
                {
                    if (item.OpensSettings)
                    {
                        menuPage = page;
                        settings = true;
                        page = focusRow = 0;
                        Draw();
                        return;
                    }
                    Close();
                    item.Invoke();
                }, true, item.Icon));
            }
            var back = Choice("Back", ExText.Get("Back"), 0, -240, 200, 34, Back);
            var prev = page > 0 ? Choice("Previous", ExText.Get("Previous"), -265, -240, 230, 32,
                () => { page--; focusRow = 0; Draw(); }) : null;
            var next = page + 1 < pages ? Choice("Next", ExText.Get("Next"), 265, -240, 230, 32,
                () => { page++; focusRow = 0; Draw(); }) : null;
            var first = entries.Count == 0 ? back : entries[0];
            var last = entries.Count == 0 ? back : entries[entries.Count - 1];
            foreach (var (i, entry) in entries.Enumerate())
                Navigate(entry, i == 0 ? back : entries[i - 1], i + 1 == entries.Count ? back : entries[i + 1], null, null);
            Navigate(back, last, first, prev, next);
            if (prev != null) Navigate(prev, last, first, null, back);
            if (next != null) Navigate(next, last, first, back, null);
            if (focusPanel != null) focusPanel.ChildSelectable = first;
            Focus(entries.Count == 0 ? back : entries[Mathf.Clamp(focusRow, 0, entries.Count - 1)]);
        }

        private void Back()
        {
            if (!settings) { Close(); return; }
            settings = false;
            settingsError = null;
            page = menuPage;
            focusRow = 0;
            Draw();
        }

        // Draw the tick with UI Images so it works with every localized font.
        private void DrawCheck(UICustomSelectable row, bool enabled)
        {
            var rect = (RectTransform)row.transform;
            var outer = Box(rect, "Checkbox", -rect.sizeDelta.x / 2 + 48, 0, 34, 34);
            var border = outer.gameObject.AddComponent<Image>();
            border.color = nativeText.color;
            border.raycastTarget = false;
            var fill = Box(outer, "Fill", 0, 0, 28, 28).gameObject.AddComponent<Image>();
            fill.color = new Color(.12f, .1f, .1f, 1);
            fill.raycastTarget = false;
            if (!enabled) return;
            TickStroke(outer, -6, -3, 12, -45);
            TickStroke(outer, 5, 1, 21, 48);
        }

        private void TickStroke(RectTransform parent, float x, float y, float length, float angle)
        {
            var stroke = Box(parent, "Tick", x, y, length, 4);
            stroke.localRotation = Quaternion.Euler(0, 0, angle);
            var image = stroke.gameObject.AddComponent<Image>();
            image.color = rowHighlight.color;
            image.raycastTarget = false;
        }

        private UICustomSelectable Choice(string name, string caption, float x, float y, float width,
            float fontSize, Action action, bool showIcon = false, Sprite sprite = null, bool checkbox = false)
        {
            var rect = Box(controls, name, x, y, width, 74);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var text = Label(rect, "Label", caption, 0, 0, width, 70, fontSize);
            float iconWidth = showIcon ? 64 : 0;
            float textWidth = Mathf.Clamp(text.GetPreferredValues(caption).x + 6, 1, width - iconWidth - 24);
            float groupWidth = textWidth + iconWidth;
            rect.sizeDelta = new Vector2(Mathf.Max(145, groupWidth + 44), 74);
            text.rectTransform.sizeDelta = new Vector2(textWidth, 70);
            text.rectTransform.anchoredPosition = new Vector2(iconWidth * .5f, 0);

            var bg = CopyFrame(rect, rowBackground);
            var glow = CopyFrame(rect, rowHighlight);
            bg.transform.SetAsFirstSibling();
            glow.transform.SetSiblingIndex(1);
            glow.gameObject.SetActive(false);
            if (showIcon && !checkbox)
            {
                float iconX = -.5f * groupWidth + 26;
                if (sprite == null) Label(rect, "Icon", "…", iconX, 0, 52, 56, 38);
                else
                {
                    var icon = Box(rect, "Icon", iconX, 0, 52, 52).gameObject.AddComponent<Image>();
                    icon.sprite = sprite;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                }
            }

            var select = rect.gameObject.AddComponent<UICustomSelectable>();
            select.targetGraphic = hit;
            select.transition = Selectable.Transition.None;
            select.parentSelectable = focusPanel;
            select.SelectEvent = new UnityEventBasedata();
            select.DeselectEvent = new UnityEventBasedata();
            select.CancelEvent = new UnityEventBasedata();
            select.SubmitEvent = new UnityEventBasedata();
            select.XEvent = new UnityEventBasedata();
            select.YEvent = new UnityEventBasedata();
            select.SelectEvent.AddListener(data => { if (data is PointerEventData) Focus(select); });
            select.CancelEvent.AddListener(data => { if (!MenuLauncher.HasLibraryDialog) Back(); });
            select.SubmitEvent.AddListener(data =>
            {
                var pointer = data as PointerEventData;
                if (!IsOpen || MenuLauncher.HasLibraryDialog || !select.isActiveAndEnabled ||
                    pointer != null && pointer.button != PointerEventData.InputButton.Left) return;
                navigationFrame = Time.frameCount;
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
                action();
            });
            var trigger = select.GetComponent<EventTrigger>();
            Bind(trigger, EventTriggerType.PointerClick, select.OnSubmit);
            Bind(trigger, EventTriggerType.Submit, select.OnSubmit);
            Bind(trigger, EventTriggerType.Move, data => navigationFrame = Time.frameCount);
            // UICustomSelectable.OnCancel can also invoke its parent; only close our own modal.
            Bind(trigger, EventTriggerType.Cancel, data => select.CancelEvent.Invoke(data));
            Bind(trigger, EventTriggerType.Select, data =>
            {
                focused = select;
                text.color = rowHighlight.color;
                glow.gameObject.SetActive(true);
            });
            Bind(trigger, EventTriggerType.Deselect, data =>
            {
                text.color = nativeText.color;
                glow.gameObject.SetActive(false);
            });
            return select;
        }

        private static void Focus(Selectable select)
        {
            var events = EventSystem.current;
            if (select != null && events != null && !events.alreadySelecting && events.currentSelectedGameObject != select.gameObject)
                events.SetSelectedGameObject(select.gameObject);
        }

        private static void Bind(EventTrigger trigger, EventTriggerType type, UnityAction<BaseEventData> action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(action);
            trigger.triggers.Add(entry);
        }

        private static void Navigate(UICustomSelectable button, Selectable up, Selectable down, Selectable left, Selectable right)
        {
            button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down,
                selectOnLeft = left, selectOnRight = right };
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static Image CopyFrame(RectTransform parent, Image native)
        {
            var image = Box(parent, native.name, 0, 0, parent.sizeDelta.x, 61).gameObject.AddComponent<Image>();
            image.sprite = native.sprite;
            image.type = native.type;
            image.color = native.color;
            image.material = native.material;
            image.raycastTarget = false;
            return image;
        }

        private TextMeshProUGUI Label(Transform parent, string name, string value, float x, float y,
            float width, float height, float size)
        {
            var text = Box(parent, name, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            // TMP applies its own default rectangle when the component attaches.
            text.rectTransform.sizeDelta = new Vector2(width, height);
            text.font = nativeText.font;
            text.fontSharedMaterial = nativeText.fontSharedMaterial;
            text.color = nativeText.color;
            text.richText = false;
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = size * .55f;
            text.enableAutoSizing = true;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }
    }
}
