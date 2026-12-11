using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPRaidBattle
{
    internal sealed class RaidListWindow : MonoBehaviour
    {
        private const float GroupHeight = 48f;
        private const float RowGap = 9f;
        private const float RaidWidth = 825f;
        private const float WindowHeight = 370f;
        private readonly List<RaidRow> rows = new List<RaidRow>();
        private GameObject nativeLayout;
        private bool layoutWasVisible;
        private Image background, highlight;
        private TextMeshProUGUI nativeText;
        private ScrollRect scroll;
        private RaidRow back;
        private int selectionFrame;
        private bool keepScrollPosition;

        internal static void Open()
        {
            var manager = SingletonBehavior<UIPopupWindowManager>.Instance;
            if (manager == null || manager.AllCheckOpen()) return;
            var panel = (UIEscPanel)manager.popupPanels[(int)UIPopupType.Esc];
            manager.OpenUI(UIPopupType.Esc);
            try
            {
                var root = Box(panel.transform, "BepRaidList", 0, 0, 0, 0);
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.gameObject.AddComponent<Image>().color = Color.clear;
                root.gameObject.AddComponent<RaidListWindow>().Build(panel);
            }
            catch
            {
                manager.CloseUI(UIPopupType.Esc);
                throw;
            }
        }

        private static void Close() => SingletonBehavior<UIPopupWindowManager>.Instance.CloseUI(UIPopupType.Esc);

        private void Build(UIEscPanel panel)
        {
            var template = panel.buttons[0];
            background = template.transform.Find("[Image]Bg").GetComponent<Image>();
            highlight = template.transform.Find("[Image]TitleFrame").GetComponent<Image>();
            nativeText = template.GetComponentInChildren<TextMeshProUGUI>(true);
            nativeLayout = template.transform.parent.gameObject;
            layoutWasVisible = nativeLayout.activeSelf;
            nativeLayout.SetActive(false);

            Label(transform, RaidText.Get("Title"), 0, 259, 900, 76, 49);
            var viewport = Box(transform, "RaidViewport", 0, 5, 890, WindowHeight);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 54;
            scroll.viewport = viewport;
            var choices = RaidCatalog.Read();
            var content = Box(viewport, "Receptions", 0, 0, 860, WindowHeight);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1);
            scroll.content = content;
            float top = 0;
            foreach (var group in choices.GroupBy(choice => choice.Tag, StringComparer.Ordinal))
            {
                float groupTop = top;
                var heading = Label(content, group.Key, 0, 0, RaidWidth - 24, GroupHeight, 30);
                heading.name = "RaidTag";
                heading.alignment = TextAlignmentOptions.MidlineLeft;
                PlaceAtTop(heading.rectTransform, top);
                top += GroupHeight;
                bool first = true;
                foreach (var choice in group)
                {
                    string reason = choice.IsUnlocked ? null : RaidText.Get("RequiresRaidClear", choice.MissingRequirements(choices));
                    var row = Choice(content, choice.Label, 0, RaidWidth, () => Launch(choice), choice.Icon, true,
                        reason, RaidProgress.IsCleared(choice.Key));
                    var rect = (RectTransform)row.transform;
                    PlaceAtTop(rect, top);
                    row.ScrollTop = first ? groupTop : top;
                    top += rect.rect.height + RowGap;
                    row.ScrollBottom = top - RowGap;
                    if (row.IsInteractable()) rows.Add(row);
                    first = false;
                }
            }
            content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(top, WindowHeight));
            if (choices.Count == 0)
                Label(content, RaidText.Get("Empty"), 0, 0, 815, 75, 32);
            if (top > WindowHeight) AddScrollbar();
            back = Choice(transform, RaidText.Get("Back"), -251, 265, Close, null, false);
            for (int i = 0; i < rows.Count; i++)
                Navigate(rows[i], i == 0 ? back : rows[i - 1], i + 1 == rows.Count ? back : rows[i + 1]);
            if (rows.Count > 0) Navigate(back, rows[rows.Count - 1], rows[0]);
            Focus(rows.Count > 0 && rows[0].ScrollBottom <= WindowHeight ? rows[0] : back);
        }

        private static void PlaceAtTop(RectTransform rect, float top)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(0, -top - rect.rect.height / 2);
        }

        private void AddScrollbar()
        {
            var track = Box(transform, "Scrollbar", 457, 5, 16, WindowHeight);
            var bg = track.gameObject.AddComponent<Image>();
            bg.color = new Color(.18f, .13f, .07f, .94f);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            var handle = Box(track, "Handle", 0, 0, 0, 0);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            var thumb = handle.gameObject.AddComponent<Image>();
            thumb.color = nativeText.color;
            bar.targetGraphic = thumb;
            bar.handleRect = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = bar;
            scroll.verticalNormalizedPosition = 1;
        }

        private void Launch(RaidChoice choice)
        {
            if (!choice.IsUnlocked) return;
            Close();
            try
            {
                if (RaidBattle.OpenSelection(choice))
                    UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Invite);
                else if (choice.Rewards.RequireStageOpen && choice.Stage.currentState == StoryState.Close)
                    Open();
                else
                    UIAlarmPopup.instance.SetAlarmText(RaidText.Get("NeedTwoFloors"));
            }
            catch (Exception e)
            {
                Debug.LogError("[B.E.P Raid Battle] " + e);
                UIAlarmPopup.instance.SetAlarmText(RaidText.Get("OpenError", e.Message));
            }
        }

        private RaidRow Choice(Transform parent, string caption, float y, float width, Action action, Sprite icon, bool isRaid,
            string lockReason = null, bool cleared = false)
        {
            var rect = Box(parent, isRaid ? "Raid" : "Back", 0, y, width, 83);
            var frame = rect.gameObject.AddComponent<Image>();
            CopyImage(background, frame);
            var glow = Box(rect, "Selection", 0, 0, width, 83).gameObject.AddComponent<Image>();
            CopyImage(highlight, glow);
            glow.rectTransform.anchorMin = Vector2.zero;
            glow.rectTransform.anchorMax = Vector2.one;
            glow.rectTransform.sizeDelta = Vector2.zero;
            glow.raycastTarget = false;
            glow.gameObject.SetActive(false);
            if (icon != null)
            {
                var image = Box(rect, "Icon", -width / 2 + 81, 0, 67, 67).gameObject.AddComponent<Image>();
                image.sprite = icon;
                image.preserveAspect = true;
                image.raycastTarget = false;
                if (lockReason != null) image.color = new Color(.68f, .68f, .68f, 1);
            }
            var label = Label(rect, caption, isRaid ? 48 : 0, 0, isRaid ? width - 174 : width - 26, 74, isRaid ? 36 : 33);
            if (isRaid) label.alignment = TextAlignmentOptions.MidlineLeft;
            var button = rect.gameObject.AddComponent<RaidRow>();
            button.targetGraphic = frame;
            button.transition = Selectable.Transition.None;
            if (lockReason != null || cleared)
            {
                const float titleHeight = 44, inset = 7;
                string status = cleared ? RaidText.Get("Cleared") : null;
                if (lockReason != null) status = cleared ? status + "\n" + lockReason : lockReason;
                var reason = Label(rect, status, 48, 0, width - 174, 32, 24);
                reason.name = lockReason == null ? "ClearStatus" : "LockReason";
                reason.alignment = TextAlignmentOptions.MidlineLeft;
                reason.enableAutoSizing = false;
                reason.enableWordWrapping = true;
                reason.overflowMode = TextOverflowModes.Overflow;
                float reasonHeight = Mathf.Max(32, Mathf.Ceil(reason.GetPreferredValues(status, width - 174, Mathf.Infinity).y));
                float rowHeight = Mathf.Max(83, titleHeight + reasonHeight + 2 * inset);
                rect.sizeDelta = new Vector2(width, rowHeight);
                label.rectTransform.sizeDelta = new Vector2(width - 174, titleHeight);
                label.rectTransform.anchoredPosition = new Vector2(48, rowHeight / 2 - inset - titleHeight / 2);
                reason.rectTransform.sizeDelta = new Vector2(width - 174, reasonHeight);
                reason.rectTransform.anchoredPosition = new Vector2(48, rowHeight / 2 - inset - titleHeight - reasonHeight / 2);
            }
            if (lockReason != null)
            {
                label.color = Color.Lerp(nativeText.color, Color.gray, .46f);
                button.interactable = false;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                return button;
            }
            button.Selection = selected =>
            {
                glow.gameObject.SetActive(selected);
                label.color = selected ? highlight.color : nativeText.color;
                if (selected) Reveal(button);
            };
            button.onClick.AddListener(() =>
            {
                if (isActiveAndEnabled && !UIAlarmPopup.instance.IsOpened()) action();
            });
            return button;
        }

        private void Reveal(RaidRow button)
        {
            selectionFrame = Time.frameCount;
            if (keepScrollPosition || button == back || scroll.content.rect.height <= WindowHeight) return;
            float top = scroll.content.anchoredPosition.y;
            float next = Mathf.Clamp(top, Mathf.Max(0, button.ScrollBottom - WindowHeight), button.ScrollTop);
            if (!Mathf.Approximately(next, top))
            {
                scroll.StopMovement();
                scroll.content.anchoredPosition = new Vector2(0, next);
            }
        }

        private static void Navigate(Selectable row, Selectable up, Selectable down) =>
            row.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down };

        private static void Focus(Selectable row)
        {
            if (EventSystem.current != null && !EventSystem.current.alreadySelecting) row.Select();
        }

        private void LateUpdate()
        {
            if (EventSystem.current == null || UIAlarmPopup.instance.IsOpened()) return;
            if (scroll.content.rect.height > WindowHeight)
            {
                float stick = Input.GetAxis("AxisVertical_RightStick");
                float distance = Mathf.Abs(stick) > .3f ? stick * WindowHeight * Time.unscaledDeltaTime : 0;
                if (Input.GetKeyDown(KeyCode.PageDown)) distance = WindowHeight * .9f;
                if (Input.GetKeyDown(KeyCode.PageUp)) distance = -WindowHeight * .9f;
                if (distance != 0)
                {
                    scroll.StopMovement();
                    scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition - distance / (scroll.content.rect.height - WindowHeight));
                }
            }
            var current = EventSystem.current.currentSelectedGameObject;
            var row = current != null ? current.GetComponent<RaidRow>() : null;
            // A wheel, scrollbar drag, or page jump may move the focused raid off-screen.
            // Keep submit on a visible action without pulling the list back under the pointer.
            if (row != null && row.transform.parent == scroll.content && row.IsInteractable())
            {
                float top = scroll.content.anchoredPosition.y;
                if (row.ScrollBottom <= top || top + WindowHeight <= row.ScrollBottom - ((RectTransform)row.transform).rect.height)
                {
                    keepScrollPosition = true;
                    Focus(rows.Find(r => r.ScrollBottom > top && r.ScrollBottom <= top + WindowHeight) ?? back);
                    keepScrollPosition = false;
                    return;
                }
            }
            if (row == null || !row.transform.IsChildOf(transform))
            {
                if (current != null && current.transform.IsChildOf(transform)) return;
                Focus(rows.Count == 0 ? back : rows[0]);
            }
            else if (Time.frameCount != selectionFrame)
            {
                if (Input.GetKeyDown(KeyCode.UpArrow) && row.navigation.selectOnUp != null) Focus(row.navigation.selectOnUp);
                else if (Input.GetKeyDown(KeyCode.DownArrow) && row.navigation.selectOnDown != null) Focus(row.navigation.selectOnDown);
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) row.onClick.Invoke();
            }
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private TextMeshProUGUI Label(Transform parent, string value, float x, float y, float w, float h, float size)
        {
            var text = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            // TMP applies its default text-container dimensions when first attached.
            text.rectTransform.sizeDelta = new Vector2(w, h);
            text.font = nativeText.font;
            text.fontSharedMaterial = nativeText.fontSharedMaterial;
            text.color = nativeText.color;
            text.alignment = TextAlignmentOptions.Center;
            text.richText = false;
            text.enableWordWrapping = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = size * .65f;
            text.fontSize = text.fontSizeMax = size;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static void CopyImage(Image from, Image to)
        {
            to.sprite = from.sprite;
            to.type = from.type;
            to.color = from.color;
            to.material = from.material;
        }

        private void OnDisable()
        {
            if (nativeLayout != null) nativeLayout.SetActive(layoutWasVisible);
            RaidCatalog.ReleaseIcons();
            if (gameObject.activeSelf) gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    internal sealed class RaidRow : Button
    {
        internal Action<bool> Selection;
        internal float ScrollTop, ScrollBottom;
        public override void OnSelect(BaseEventData data) { base.OnSelect(data); Selection?.Invoke(true); }
        public override void OnDeselect(BaseEventData data) { base.OnDeselect(data); Selection?.Invoke(false); }
        public override void OnPointerEnter(PointerEventData data)
        {
            base.OnPointerEnter(data);
            if (IsInteractable() && data.pointerCurrentRaycast.isValid && EventSystem.current != null && !EventSystem.current.alreadySelecting) Select();
        }
    }
}
