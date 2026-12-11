using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.CustomReceptionLine
{
    internal sealed partial class Story_Invitation : MonoBehaviour
    {
        private static readonly Color Ivory = new Color32(255, 232, 183, 255);
        private static Story_Invitation activeView;
        internal StoryLine line;
        private readonly List<GameObject> hiddenPanels = new List<GameObject>();
        private UIInvitationPanel panel;
        private RectTransform chapterTitle;
        private Button entry;
        private UICustomSelectable start;
        private UICustomGraphicObject sendButton;
        private Animator sendHighlight;
        private Image curtain, receiverIcon, receiverGlow;
        private RectTransform route;
        private TextMeshProUGUI receiver;
        private Coroutine transition;
        private int selectedStage = -1;

        [HarmonyPatch(typeof(UIInvitationPanel), nameof(UIInvitationPanel.OnOpen))]
        private static class Patch_OpenInvitation
        {
            private static void Postfix(UIInvitationPanel __instance)
            {
                // Story archives have a separate copy of the chapter map.
                if (UI.UIController.Instance.CurrentUIPhase != UIPhase.Invitation) return;
                var resume = StoryLine.TakeReturn();
                var root = __instance.ActiveControl;
                var slots = __instance.InvCenterStoryPanel.GetComponentsInChildren<UIStoryProgressIconSlot>(true);
                var template = slots.FirstOrDefault(slot => !slot._ischapterIcon && slot.currentStory == UIStoryLine.Rats);
                if (template?.IconLevels == null) return;
                foreach (var definition in StoryLine.Catalog)
                {
                    var view = root.GetComponents<Story_Invitation>().FirstOrDefault(item => item.line == definition);
                    if (!definition.IsUnlocked || LibraryModel.Instance.GetChapter() < definition.Grade)
                    {
                        if (view?.entry != null) view.entry.gameObject.SetActive(false);
                        continue;
                    }
                    if (!definition.CanRender(template.IconLevels.Length, out var error))
                    {
                        Debug.LogWarning("[BEPFTU.CustomReceptionLine] " + definition.Id + " - " + error);
                        continue;
                    }
                    if (view == null)
                    {
                        view = root.AddComponent<Story_Invitation>();
                        view.line = definition;
                    }
                    view.Attach(__instance);
                    if (resume == definition && view.entry != null) view.ShowRoute(expandStages: true);
                }
            }
        }

        [HarmonyPatch(typeof(UIInvitationPanel), nameof(UIInvitationPanel.OnCancel))]
        private static class Patch_CancelInvitation
        {
            private static bool Prefix(UIInvitationPanel __instance)
            {
                var view = activeView;
                if (view == null || view.panel != __instance || !view.OwnsInput) return true;
                if (view.transition == null && view.CanUseRoute())
                {
                    if (view.StagesOpen) view.ToggleStages();
                    else view.Switch(false);
                }
                return false;
            }
        }

        [HarmonyPatch(typeof(UIInvitationPanel), nameof(UIInvitationPanel.OnLeftMenuEvent))]
        private static class Patch_InvitationShortcut
        {
            private static bool Prefix(UIInvitationPanel __instance)
            {
                var view = activeView;
                if (view == null || view.panel != __instance || !view.OwnsInput) return true;
                if (view.transition == null && view.CanUseRoute()) view.line.StartReception(view.selectedStage);
                return false;
            }
        }

        [HarmonyPatch]
        private static class Patch_NativePanelNavigation
        {
            // Both shoulder shortcuts dereference the currently selected native panel,
            // which is inactive while the alternate map owns the invitation screen.
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIControlManager), nameof(UIControlManager.OnLBEvent));
                yield return AccessTools.Method(typeof(UIControlManager), nameof(UIControlManager.OnRBEvent));
            }

            private static bool Prefix() => activeView == null || !activeView.OwnsInput || !activeView.CanUseRoute();
        }

        private bool OwnsInput => transition != null || route != null && route.gameObject.activeSelf;
        private bool CanUseRoute() => UI.UIController.Instance.CurrentUIPhase == UIPhase.Invitation &&
            !UI.UIController.Instance.AllCheckOpen() && !UIAlarmPopup.instance.IsOpened() &&
            !SingletonBehavior<UIPopupWindowManager>.Instance.AllCheckOpen();

        private void Attach(UIInvitationPanel owner)
        {
            panel = owner;
            if (entry != null)
            {
                entry.gameObject.SetActive(true);
                return;
            }
            foreach (var slot in panel.InvCenterStoryPanel.GetComponentsInChildren<UIStoryProgressIconSlot>(true))
            {
                if (!slot._ischapterIcon || (int)slot.CurrentGrade != line.Grade) continue;
                chapterTitle = (RectTransform)slot.transform.Find("[Rect]ChapterTitle");
                if (chapterTitle == null) continue;
                entry = BuildChapterSwitch(chapterTitle, line.Id + "_Entry", () => Switch(true));
                break;
            }
        }

        internal bool AvailableForList => isActiveAndEnabled && entry != null && entry.gameObject.activeInHierarchy && line.IsUnlocked;

        internal bool TrySelect(StageClassInfo stage)
        {
            if (!AvailableForList || activeView != null || !CanUseRoute()) return false;
            int index = line.IndexOf(stage);
            if (!line.CanPlayStage(index)) return false;
            ShowRoute(false);
            currentNode = receptions.First(n => index >= n.first && index < n.first + n.status.Length);
            SetStagesOpen(true);
            SetSelection(index);
            return true;
        }

        private void Switch(bool open)
        {
            if (transition != null || !CanUseRoute() || open && (!line.IsUnlocked || activeView != null && activeView != this)) return;
            if (curtain == null)
            {
                var rect = Box(transform, "BEPStoryFade", 0, 0, 0, 0);
                Stretch(rect, Vector2.zero, Vector2.zero);
                var canvas = rect.gameObject.AddComponent<Canvas>();
                canvas.overrideSorting = true;
                var rootCanvas = panel.GetComponentInParent<Canvas>().rootCanvas;
                canvas.sortingLayerID = rootCanvas.sortingLayerID;
                canvas.sortingOrder = rootCanvas.sortingOrder + 10;
                rect.gameObject.AddComponent<GraphicRaycaster>();
                curtain = rect.gameObject.AddComponent<Image>();
                curtain.color = Color.clear;
            }
            UISoundManager.instance.PlayEffectSound(open ? UISoundType.Ui_EnemyButton : UISoundType.Ui_Cancel);
            activeView = this;
            transition = StartCoroutine(FadeRoute(open));
        }

        private IEnumerator FadeRoute(bool open)
        {
            curtain.gameObject.SetActive(true);
            curtain.transform.SetAsLastSibling();
            yield return Fade(0f, 1f);
            if (open) ShowRoute(expandStages: false);
            else
            {
                RestoreMap();
                // Re-enabling the native panel leaves each book slot's animator in its hidden state.
                foreach (var slot in panel.InvRightMainPanel.invitationbookSlots)
                    if (slot.isActiveAndEnabled) slot.StartFullAnim();
                if (panel.InvLeftInfoPanel.CurrentShowState != UIInvShowInfoState.None)
                    UI.UIController.Instance.SetBgState(UI.UIController.UIBGPhase.All);
            }
            yield return null;
            yield return Fade(1f, 0f);
            curtain.gameObject.SetActive(false);
            transition = null;
            if (!open) activeView = null;
        }

        private void ShowRoute(bool expandStages)
        {
            if (route == null) BuildRoute();
            activeView = this;
            EnterStoryMap();
            HideNative(panel.InvCenterStoryPanel.transform.parent.gameObject);
            HideNative(panel.InvLeftInfoPanel.transform.parent.gameObject);
            HideNative(panel.InvRightMainPanel.transform.parent.gameObject);
            UI.UIController.Instance.SetBgState(UI.UIController.UIBGPhase.Right);
            route.gameObject.SetActive(true);
            FitChapterCaption();
            ShowStageNodes(expandStages);
        }

        private IEnumerator Fade(float from, float to)
        {
            const float duration = 0.22f;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                curtain.color = new Color(0, 0, 0, Mathf.SmoothStep(from, to, t / duration));
                yield return null;
            }
            curtain.color = new Color(0, 0, 0, to);
        }

        private void HideNative(GameObject target)
        {
            if (!target.activeSelf) return;
            hiddenPanels.Add(target);
            target.SetActive(false);
        }

        private void RestoreMap()
        {
            if (route != null) route.gameObject.SetActive(false);
            foreach (var target in hiddenPanels)
                if (target != null) target.SetActive(true);
            hiddenPanels.Clear();
            LeaveStoryMap();
        }

        private void OnDisable()
        {
            if (activeView == this) activeView = null;
            StopAllCoroutines();
            transition = null;
            if (curtain != null) curtain.gameObject.SetActive(false);
            RestoreMap();
            if (route != null)
            {
                Destroy(route.gameObject);
                route = null;
            }
        }

        private void BuildRoute()
        {
            route = Box(transform, line.Id + "_Map", 0, 0, 0, 0);
            Stretch(route, Vector2.zero, Vector2.zero);
            route.gameObject.SetActive(false);
            BuildStoryMap();
            BuildStoryInvitation();
        }

        private void BuildStoryInvitation()
        {
            var native = panel.InvRightMainPanel;
            var frames = native.transform.Find("[Rect]Frames");
            CopyRailImage(frames.Find("[Image]MainFrame").GetComponent<Image>());
            CopyRailImage(frames.Find("[Image]UpperLabelFrame").GetComponent<Image>());
            CopyRailImage(frames.Find("[Image]CenterFrame").GetComponent<Image>());
            CopyRailImage(frames.Find("[Image]CenterLabelFrae").GetComponent<Image>());
            var texts = native.transform.Find("[Rect]InvTexts");
            var title = CopyRailText(texts.Find("[Text]Title_TextMesh"), "StoryTitle", line.Title);
            title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 505);
            title.enableWordWrapping = false;
            title.enableAutoSizing = true;
            var description = CopyRailText(texts.Find("[Text]Context_TextMesh"), "StoryRules", line.Description);
            // Extend the explanation down into the space normally used for invitation books.
            var rect = description.rectTransform;
            const float extraHeight = 120f;
            rect.anchoredPosition -= Vector2.up * ((1f - rect.pivot.y) * extraHeight);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rect.rect.height + extraHeight);
            description.alignment = TextAlignmentOptions.Top;
            description.enableWordWrapping = true;
            CopyRailText(texts.Find("[Text]Receiver_TextMesh"), "RecipientCaption", "@ui_invitation_receiver");
            receiverGlow = CopyRailImage(native.LowerIconGlow);
            receiverIcon = CopyRailImage(native.LowerIcon);
            receiver = CopyRailText(native.LowerIcon.transform.parent.Find("[Text]ReceiverName_TextMesh"), "Recipient", null);

            sendButton = Instantiate(native.button_SendButton, MapRect((RectTransform)native.button_SendButton.transform.parent), false);
            sendButton.name = "StartStoryReception";
            sendButton.gameObject.SetActive(true);
            var caption = sendButton.GetComponentInChildren<TextMeshProUGUI>(true);
            SetStoryText(caption, line.StartCaption ?? StoryLine.Caption("接待を始める", "Start reception"));
            start = sendButton.selectable;
            start.GetComponent<EventTrigger>().triggers.Clear();
            ResetStageEvents(start);
            start.parentSelectable = receptions[0].controls;
            start.navigation = new Navigation { mode = Navigation.Mode.Explicit };
            start.SubmitEvent.AddListener(data =>
            {
                if (transition == null && CanUseRoute()) line.StartReception(selectedStage);
            });
            start.SelectEvent.AddListener(data => sendButton.SetHighlighted());
            start.DeselectEvent.AddListener(data => sendButton.SetDefault());
            start.CancelEvent.AddListener(data =>
            {
                if (transition == null && CanUseRoute() && StagesOpen) ToggleStages();
            });
            sendHighlight = sendButton.transform.Find("[Image]FrameGlow (1)").GetComponent<Animator>();
        }

        private Image CopyRailImage(Image source)
        {
            var image = CopyMapImage(source, MapRect(source.rectTransform));
            image.canvasRenderer.SetColor(UIColorManager.Manager.GetUIColor(UIColor.Default));
            return image;
        }

        private TextMeshProUGUI CopyRailText(Transform source, string name, string key)
        {
            var text = Instantiate(source.GetComponent<TextMeshProUGUI>(), MapRect((RectTransform)source.parent), false);
            text.name = name;
            SetStoryText(text, key);
            return text;
        }

        private static void SetStoryText(TextMeshProUGUI label, string key)
        {
            // Keep the game's localized font and material updates with the branch's caption.
            var loader = label.GetComponent<UITextDataLoader>();
            if (loader != null) loader.enabled = false;
            label.raycastTarget = false;
            label.text = StoryLine.Localize(key);
        }

        private void SetSelection(int index)
        {
            selectedStage = index;
            bool on = index >= 0;
            sendButton.interactable = on;
            if (sendHighlight != null) sendHighlight.enabled = on;
            var sprites = UISpriteDataManager.instance;
            var stage = on ? line.GetStage(index) : null;
            var icon = on ? GetReceptionIcon(index) : sprites._questionicon[0];
            receiver.text = on ? Singleton<StageNameXmlList>.Instance.GetName(stage) : "???";
            receiverIcon.sprite = icon.icon;
            receiverIcon.canvasRenderer.SetColor(Color.white);
            receiverIcon.color = on ? Color.white : UIColorManager.Manager.GetUIColor(UIColor.Default);
            receiverIcon.SetNativeSize();
            receiverGlow.enabled = on;
            if (on)
            {
                receiverGlow.sprite = icon.iconGlow;
                receiverGlow.SetNativeSize();
                start.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnLeft = currentNode.slot.IconLevels[index - currentNode.first].selectable };
            }
            RefreshStageHighlights();
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private static void Stretch(RectTransform rect, Vector2 lower, Vector2 upper)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = lower;
            rect.offsetMax = upper;
        }

        private static Image Art(Transform parent, string name, Sprite sprite, float x, float y,
            float w, float h, Color color, bool preserve = false)
        {
            var image = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = preserve;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string name, string key, float x, float y,
            float w, float h, int size, Color color, bool heading = false)
        {
            var label = Box(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            SingletonBehavior<LocalizedFontSetter>.Instance.SetLocalizedFont(label, heading ? FontType.FONT_HEAD : FontType.FONT_BODY);
            label.text = StoryLine.Localize(key);
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        private Button IconButton(Transform parent, string name, float x, float y, float size, UnityAction action)
        {
            var hit = Box(parent, name, x, y, size, size);
            var icon = Art(hit, "Icon", line.ButtonIcon ?? line.Emblem ?? UISpriteDataManager.instance.GetStoryIcon("Workshop").icon, 0, 0, size, size, Color.white, true);
            return AddButton(hit, icon, action);
        }

        private static Button AddButton(RectTransform rect, Graphic art, UnityAction action)
        {
            rect.gameObject.AddComponent<Image>().color = Color.clear;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            var colors = button.colors;
            colors.normalColor = new Color(.86f, .86f, .86f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(.68f, .68f, .68f);
            colors.disabledColor = new Color(.55f, .55f, .55f, .65f);
            button.colors = colors;
            if (action != null) button.onClick.AddListener(action);
            return button;
        }
    }
}
