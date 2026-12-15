using System;
using System.Collections.Generic;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.ReceptionList
{
    public sealed partial class ReceptionListView : MonoBehaviour
    {
        // The native invitation panel has a 1920 x 1080 reference rect and a 550-unit right column.
        private const float DrawerWidth = 416f;
        private const float ContentWidth = DrawerWidth - 40f;
        private static readonly Color Gold = new Color32(232, 186, 113, 255);
        private static readonly Color Paper = new Color32(246, 233, 209, 255);
        private static readonly Color Ink = new Color32(17, 14, 14, 253);
        private readonly List<Button> buttons = new List<Button>();
        private UIInvitationPanel panel;
        private Button toggle;
        private RectTransform drawer, viewport, content, track;
        private ScrollRect scroll;
        private TextMeshProUGUI feedback;
        private Sprite inviteIcon, groupBand, rowFrame, arrow;
        private List<ReceptionGroup> groups;
        private string expandedKey;
        private float savedOffset;
        private Coroutine choosing;

        internal static void Attach(UIInvitationPanel panel)
        {
            var host = panel.ActiveControl.transform;
            var previous = host.GetComponentInChildren<ReceptionListView>(true);
            if (previous != null)
            {
                previous.transform.SetAsLastSibling();
                previous.CloseDrawer();
                return;
            }
            var root = Box(host, "ReceptionList", 0, 0, 0, 0);
            Fill(root);
            root.gameObject.AddComponent<Canvas>();
            root.gameObject.AddComponent<GraphicRaycaster>();
            var view = root.gameObject.AddComponent<ReceptionListView>();
            view.panel = panel;
            view.Build();
        }

        internal static bool TryClose(UIInvitationPanel panel)
        {
            var view = panel.ActiveControl.GetComponentInChildren<ReceptionListView>(true);
            if (view == null || !view.drawer || !view.drawer.gameObject.activeSelf || !view.Available || ModalOpen()) return false;
            view.CloseDrawer();
            UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Cancel);
            return true;
        }

        private static bool ModalOpen()
        {
            return UIAlarmPopup.instance.IsOpened() || UI.UIController.Instance.AllCheckOpen()
                || SingletonBehavior<UIPopupWindowManager>.Instance.AllCheckOpen();
        }

        private bool Available => UI.UIController.Instance.CurrentUIPhase == UIPhase.Invitation
            && panel.CurrentPhaseState == UIInvitationPhaseState.Story
            && panel.InvCenterStoryPanel.isActiveAndEnabled && panel.InvRightMainPanel.isActiveAndEnabled
            && !panel.InvRightMainPanel.confirmAreaRoot.activeInHierarchy;

        private void Build()
        {
            var native = panel.InvRightMainPanel.transform;
            var controls = UI.UIController.Instance.GetUIPanel(UIPanelType.ControlButton);
            foreach (var item in controls.GetComponentsInChildren<UIMenuItem>(true))
                if (item.TapState == UIMainMenuTap.Invitation)
                {
                    inviteIcon = SpriteAt(item.transform, "Image");
                    break;
                }
            const string custom = "[Rect]CustomMode/[Rect]CustomNurmalInvPanel/";
            rowFrame = SpriteAt(native, custom + "[Mask]Rect/[Layout]Vertical/[Script]CustomInvSlot/[Image]Frame");
            arrow = SpriteAt(native, custom + "[Button]ScrollUp");
            groupBand = SpriteAt(native, "[Rect]Frames/[Image]CenterFrame");

            var trigger = Box(transform, "Toggle", 0, 0, 89, 89);
            trigger.anchorMin = trigger.anchorMax = trigger.pivot = new Vector2(1, 1);
            trigger.anchoredPosition = new Vector2(-548, -65);
            var icon = Art(trigger, inviteIcon, 0, 0, 89, 89, Color.white);
            toggle = MakeButton(trigger, icon);
            toggle.onClick.AddListener(ToggleDrawer);

            drawer = Box(transform, "Drawer", 0, 0, 0, 0);
            drawer.anchorMin = new Vector2(1, 0);
            drawer.anchorMax = Vector2.one;
            drawer.offsetMin = new Vector2(-540 - DrawerWidth, 42);
            drawer.offsetMax = new Vector2(-540, -151);
            drawer.gameObject.AddComponent<Image>().color = Ink;

            var corner = Art(drawer, SpriteAt(native, "[Rect]Frames/[Image]LowerBgDownFrame"), 0, 0, 310, 110, new Color32(164, 128, 91, 122));
            corner.rectTransform.anchorMin = corner.rectTransform.anchorMax = Vector2.right;
            corner.rectTransform.pivot = Vector2.right;
            corner.rectTransform.anchoredPosition = new Vector2(-4, 4);
            Fill(Art(drawer, SpriteAt(native, "[Rect]Frames/[Image]MainFrame"), 0, 0, 0, 0, Gold).rectTransform);
            Label(drawer, Local("招待一覧", "Reception List", "접대 목록", "接待列表"), 18, 17, DrawerWidth - 36, 43,
                30, Paper, TextAlignmentOptions.Center);
            Art(drawer, SpriteAt(native, "[Rect]Frames/[Image]UpperLabelFrame"), (DrawerWidth - 138) / 2, 59, 138, 12, Gold);
            BuildFilters();

            viewport = Box(drawer, "Viewport", 0, 0, 0, 0);
            Fill(viewport, 12, ResultsTop, 28, 18);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Box(viewport, "Content", 0, 0, ContentWidth, 0);
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 59f;

            track = Box(drawer, "Scrollbar", 0, 0, 0, 0);
            track.anchorMin = new Vector2(1, 0);
            track.anchorMax = Vector2.one;
            track.offsetMin = new Vector2(-22, 24);
            track.offsetMax = new Vector2(-13, -ResultsTop - 8);
            track.gameObject.AddComponent<Image>().color = new Color32(62, 51, 42, 255);
            var handle = Box(track, "Handle", 0, 0, 0, 0);
            Fill(handle);
            var grip = handle.gameObject.AddComponent<Image>();
            grip.color = Gold;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = grip;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            feedback = Label(drawer, "", 16, 0, DrawerWidth - 32, 66, 19, Paper, TextAlignmentOptions.Center);
            var rect = feedback.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(16, 12);
            feedback.gameObject.SetActive(false);
            drawer.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (toggle == null) return;
            bool available = Available;
            if (toggle.gameObject.activeSelf != available) toggle.gameObject.SetActive(available);
            if (!available)
            {
                if (drawer.gameObject.activeSelf) CloseDrawer();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab) && string.IsNullOrEmpty(Input.compositionString) && !ModalOpen()) ToggleDrawer();
            if (!drawer.gameObject.activeSelf) return;
            if (ModalOpen()) { CloseDrawer(); return; }
            if (Input.GetMouseButtonDown(0))
            {
                var canvas = GetComponentInParent<Canvas>().rootCanvas;
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                if (!RectTransformUtility.RectangleContainsScreenPoint(drawer, Input.mousePosition, camera)
                    && !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)toggle.transform, Input.mousePosition, camera))
                    CloseDrawer();
            }
        }

        private void OnDisable()
        {
            if (drawer != null) CloseDrawer();
        }

        private void ToggleDrawer()
        {
            if (!Available || ModalOpen()) return;
            if (drawer.gameObject.activeSelf)
            {
                CloseDrawer();
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Cancel);
                return;
            }
            groups = ReceptionCatalog.Build(panel);
            drawer.gameObject.SetActive(true);
            Rebuild(null, 0);
            UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
        }

        private void CancelSelection()
        {
            if (choosing != null) StopCoroutine(choosing);
            choosing = null;
            SetFeedback("");
        }

        private void CloseDrawer()
        {
            if (!drawer || !drawer.gameObject.activeSelf) return;
            savedOffset = content.anchoredPosition.y;
            CancelSelection();
            scroll.StopMovement();
            hoveredGrade = 0;
            drawer.gameObject.SetActive(false);
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                && EventSystem.current.currentSelectedGameObject.transform.IsChildOf(drawer))
                EventSystem.current.SetSelectedGameObject(toggle.gameObject.activeInHierarchy ? toggle.gameObject : null);
        }

        private static string Key(ReceptionGroup group)
        {
            return group.Chapter > 0 ? "chapter/" + group.Chapter : "mod/" + group.PackageId;
        }

        private void Rebuild(ReceptionGroup anchor, float anchorOffset, bool keepFocus = false)
        {
            foreach (Transform child in content)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            buttons.Clear();
            float y = 0;
            Button focus = null;
            float offset = savedOffset;
            int count = 0;
            var selectedStage = panel.CurrentStage ?? panel.InvRightMainPanel.GetBookRecipe();
            foreach (var group in groups)
            {
                var entries = group.MatchingEntries(query, danger);
                if (entries.Count == 0) continue;
                count += entries.Count;
                if (expandedKey == null) expandedKey = Key(group);
                bool expanded = Key(group) == expandedKey;
                var header = AddGroup(group, expanded, y, entries.Count);
                if (anchor == group) { offset = y - anchorOffset; focus = header; }
                y += 50;
                if (expanded)
                {
                    bool? lastGeneral = null;
                    foreach (var entry in entries)
                    {
                        if (group.Chapter > 0 && lastGeneral != entry.IsGeneral)
                        {
                            var name = ReceptionCatalog.CategoryName(entry.IsGeneral);
                            Label(content, name, 19, y, ContentWidth - 38, 32, 17, Gold);
                            lastGeneral = entry.IsGeneral;
                            y += 32;
                        }
                        AddEntry(entry, y, selectedStage != null && entry.Stage.id == selectedStage.id);
                        y += 48;
                    }
                    y += 5;
                }
                y += 3;
            }
            UpdateFilters(count);
            if (count == 0)
            {
                var empty = Filtering
                    ? Local("条件に合う接待はありません", "No matching receptions", "조건에 맞는 접대가 없습니다", "没有符合条件的接待")
                    : Local("選択できる招待はありません", "No receptions available", "선택할 수 있는 접대가 없습니다", "暂无可选接待");
                Label(content, empty, 8, 12, ContentWidth - 16, 60, 21, Paper, TextAlignmentOptions.Center);
                y = 72;
            }
            content.sizeDelta = new Vector2(ContentWidth, y);
            scroll.StopMovement();
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(offset, 0, Mathf.Max(0, y - viewport.rect.height)));
            // Explicit neighbors keep a keyboard move inside this drawer, including off-screen rows.
            foreach (var (i, button) in buttons.Enumerate())
            {
                button.navigation = Links(i > 0 ? buttons[i - 1] : grades[Mathf.Max(0, danger - 1)],
                    i + 1 < buttons.Count ? buttons[i + 1] : null);
            }
            if (focus != null) focus.Select();
            else if (!keepFocus) toggle.Select();
        }

        private Button AddGroup(ReceptionGroup group, bool expanded, float y, int count)
        {
            var rect = Box(content, "Group " + group.Title, 1, y, ContentWidth - 2, 50);
            var band = Art(rect, groupBand, 0, 0, ContentWidth - 2, 50, Color.white);
            var button = MakeButton(rect, band);
            Sprite glyph = inviteIcon;
            if (group.Chapter > 0)
            {
                var icons = UISpriteDataManager.instance._bookGradeFilterIcon;
                if (group.Chapter <= icons.Count)
                {
                    var grade = icons[group.Chapter - 1];
                    glyph = grade.icon;
                    if (grade.iconGlow != null) Art(rect, grade.iconGlow, 5, 3, 48, 44, Gold, true);
                }
            }
            Art(rect, glyph, 5, 3, 48, 44, Color.white, true);
            Label(rect, group.Title, 59, 1, ContentWidth - (Filtering ? 148 : 103), 48, 22, Paper);
            if (Filtering)
                Label(rect, count.ToString(), ContentWidth - 89, 1, 42, 48, 19, Gold, TextAlignmentOptions.Right);
            var chevron = Art(rect, arrow, ContentWidth - 37, 14, 25, 22, Gold, true);
            chevron.rectTransform.pivot = Vector2.one * .5f;
            chevron.rectTransform.anchoredPosition += new Vector2(12.5f, -11);
            // The native up-button sprite points upward.
            chevron.rectTransform.localEulerAngles = new Vector3(0, 0, expanded ? 180 : -90);
            button.onClick.AddListener(() =>
            {
                CancelSelection();
                float position = -rect.anchoredPosition.y - content.anchoredPosition.y;
                expandedKey = expanded ? "" : Key(group);
                Rebuild(group, position);
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
            });
            buttons.Add(button);
            return button;
        }

        private void AddEntry(ReceptionEntry entry, float y, bool selected)
        {
            var rect = Box(content, "Stage " + entry.Name, 5, y, ContentWidth - 10, 47);
            var frame = Art(rect, rowFrame, 0, 0, ContentWidth - 10, 47, Color.white);
            var button = MakeButton(rect, frame);
            if (entry.IconGlow != null) Art(rect, entry.IconGlow, 8, 3, 46, 41, Paper, true);
            Art(rect, entry.Icon != null ? entry.Icon : inviteIcon, 8, 3, 46, 41, Color.white, true);
            Label(rect, entry.Name, 62, 1, ContentWidth - 91, 45, 21, selected ? Gold : Paper);
            button.onClick.AddListener(() =>
            {
                CancelSelection();
                SetFeedback(Local("招待に使う本を確認中…", "Checking invitation books…", "초대장에 쓸 책 확인 중…", "正在检查邀请所需书籍…"));
                choosing = StartCoroutine(ReceptionSelection.Select(panel, entry.Stage, (ok, reason) =>
                {
                    choosing = null;
                    if (ok) CloseDrawer();
                    else SetFeedback(reason);
                }));
            });
            buttons.Add(button);
        }

        private void SetFeedback(string message)
        {
            feedback.text = message;
            bool show = !string.IsNullOrEmpty(message);
            feedback.gameObject.SetActive(show);
            viewport.offsetMin = new Vector2(12, show ? 82 : 18);
            track.offsetMin = new Vector2(-22, show ? 88 : 24);
        }

        // Bring keyboard-selected off-screen rows into the clipped scroll area.
        private void LateUpdate()
        {
            if (!drawer || !drawer.gameObject.activeSelf || EventSystem.current == null) return;
            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected == null || selected == lastFocus) return;
            lastFocus = selected;
            var item = selected.transform as RectTransform;
            if (item == null || item.parent != content) return;
            float top = -item.anchoredPosition.y;
            float offset = Mathf.Clamp(content.anchoredPosition.y, top + item.rect.height - viewport.rect.height, top);
            content.anchoredPosition = new Vector2(0, Mathf.Max(0, offset));
        }
        private GameObject lastFocus;

        private static Sprite SpriteAt(Transform root, string path)
        {
            var child = root.Find(path);
            var image = child != null ? child.GetComponent<Image>() : null;
            return image != null ? image.sprite : null;
        }

        private static Button MakeButton(RectTransform rect, Image graphic)
        {
            rect.gameObject.AddComponent<Image>().color = Color.clear;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            var colors = button.colors;
            colors.normalColor = new Color32(220, 192, 148, 255);
            colors.highlightedColor = colors.selectedColor = new Color32(255, 237, 192, 255);
            colors.pressedColor = new Color32(175, 127, 66, 255);
            button.colors = colors;
            return button;
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private static void Fill(RectTransform rect, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static Image Art(Transform parent, Sprite sprite, float x, float y, float w, float h, Color color, bool preserve = false)
        {
            var image = Box(parent, sprite != null ? sprite.name : "Art", x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = sprite != null ? color : Color.clear;
            image.preserveAspect = preserve;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string value, float x, float y, float w, float h, float size,
            Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var text = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            // TMP initializes newly added components to 200 x 50, regardless of the original rect.
            text.rectTransform.sizeDelta = new Vector2(w, h);
            SingletonBehavior<LocalizedFontSetter>.Instance.SetLocalizedFont(text, FontType.FONT_BODY);
            text.richText = false;
            text.raycastTarget = false;
            text.text = value;
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = 15;
            text.enableAutoSizing = true;
            text.alignment = alignment;
            text.color = color;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        private static string Local(string jp, string en, string kr, string cn)
        {
            switch (Singleton<LocalizedTextLoader>.Instance.CurrentLanguage.ToLowerInvariant())
            {
                case "jp": return jp;
                case "kr": return kr;
                case "cn": case "trcn": return cn;
                default: return en;
            }
        }
    }
}
