using System;
using System.Linq;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal abstract class PageWorkbenchPanel : UIPanel
    {
        protected const string LeftFrames = "[Rect]LeftPanel/[Rect]Frames/";
        protected const string CentreFrame = "[Script]CenterPanel/EquippedPageListPanel/";
        protected const string ApplySkin = CentreFrame + "[Rect]ApplyAndCancel/[Button]Apply/";
        protected const string RightPanel = "[Script]RightPanel/[Rect]PassiveBookListPanel/";
        protected static readonly Color Paper = new Color(.95f, .88f, .74f);
        protected static readonly Color Muted = new Color(.72f, .68f, .60f);
        private static Sprite checkmark;
        protected TMP_FontAsset font;
        protected Color gold;
        protected Transform skin;

        protected static RectTransform Box(Transform parent, string name, float x, float y, float w, float h) => NativePageWidgets.Box(parent, name, x, y, w, h);

        protected static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        // Only borrow the artwork. The attribution components operate on key-page
        // inventory and must remain attached to their own panel and event targets.
        protected Image Skin(Transform parent, string path, float x, float y, float w, float h) =>
            NativePageWidgets.Skin(skin, parent, path, x, y, w, h);

        protected void Section(Transform parent, float x, float y, float w, float h)
        {
            Skin(parent, LeftFrames + "[Rect]Lower/Image", x + 9, y + 8, w - 18, h - 18);
            Skin(parent, LeftFrames + "[Rect]Lower/[Image]CenterFrame", x, y, w, h);
        }

        protected TextMeshProUGUI Label(Transform parent, string value, float x, float y, float w, float h,
            float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft) =>
            NativePageWidgets.Label(font, parent, value, x, y, w, h, size, color, align);

        protected static void FitLine(TextMeshProUGUI text, float minimumSize)
        {
            text.enableWordWrapping = false;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = minimumSize;
            text.enableAutoSizing = true;
        }

        protected Button ButtonArea(Transform parent, string name, float x, float y, float w, float h, Action action)
        {
            var rect = Box(parent, name, x, y, w, h);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.onClick.AddListener(() =>
            {
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
                action();
            });
            return button;
        }

        protected void ForbiddenToggle(Transform parent, string name, float x, float y, float width,
            bool selected, Action toggle)
        {
            bool unlocked = CompositionStore.StoryCleared;
            var button = ButtonArea(parent, name, x, y, width, 65, () =>
            {
                if (CompositionStore.StoryCleared) toggle();
            });
            const string frame = LeftFrames + "[Rect]Lower/[Image]CenterFrame";
            button.targetGraphic = Skin(button.transform, frame, 0, 0, width, 65);
            button.interactable = unlocked;
            var color = selected ? ForbiddenPageStyle.Red : unlocked ? gold : Muted;
            Skin(button.transform, frame, 16, 15, 36, 36).color = color;
            if (selected)
            {
                if (checkmark == null)
                    checkmark = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(sprite => sprite.name == "Checkmark");
                if (checkmark != null)
                {
                    var mark = Box(button.transform, "Checkmark", 18, 15, 32, 32).gameObject.AddComponent<Image>();
                    mark.sprite = checkmark;
                    mark.raycastTarget = false;
                    // The native checkmark is dark gray. Use its silhouette so the tick
                    // stays legible against the dark attribution frame in both menus.
                    mark.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                    var tick = Box(mark.transform, "Tick", 0, 0, 32, 32).gameObject.AddComponent<Image>();
                    tick.color = Paper;
                    tick.raycastTarget = false;
                }
                else Label(button.transform, "×", 17, 14, 34, 35, 25, Paper, TextAlignmentOptions.Center);
            }
            FitLine(Label(button.transform, L10n.Get("FusionForbiddenToggle"), 64, 0, width - 76,
                unlocked ? 65 : 40, 25, color), 16);
            if (!unlocked)
                FitLine(Label(button.transform, L10n.Get("CoreForbiddenLocked"), 64, 36, width - 76, 25, 17, Muted), 13);
        }

        protected Button ActionButton(Transform parent, string captionKey, float x, float y, float w, float h,
            Action action, bool enabled = true, bool active = false)
        {
            var button = ButtonArea(parent, captionKey, x, y, w, h, action);
            var image = Skin(button.transform, ApplySkin + "Image", 0, 0, w, h);
            image.color = active ? gold : new Color(.61f, .46f, .29f);
            var frame = Skin(button.transform, ApplySkin + "[Image]buttonImage", 1, -2, w - 2, h + 4);
            frame.color = Color.white;
            button.targetGraphic = frame;
            var colors = button.colors;
            colors.normalColor = active ? new Color(1, .92f, .56f) : gold;
            colors.highlightedColor = colors.selectedColor = new Color(1f, .92f, .63f);
            colors.pressedColor = Color.white;
            colors.disabledColor = new Color(.29f, .27f, .23f);
            button.colors = colors;
            button.gameObject.AddComponent<CanvasGroup>();
            SetButtonEnabled(button, enabled);
            var title = Label(button.transform, L10n.Get(captionKey), 6, -1, w - 12, h, h > 44 ? 25 : 20,
                enabled ? (active ? Color.white : gold) : Muted, TextAlignmentOptions.Center);
            FitLine(title, 16);
            return button;
        }

        protected static void SetButtonEnabled(Button button, bool enabled)
        {
            button.interactable = enabled;
            button.GetComponent<CanvasGroup>().alpha = enabled ? 1f : .43f;
        }

        protected TMP_InputField TextField(Transform parent, string name, string hint, float x, float y, float w, int limit = 0)
        {
            var rect = Box(parent, name, x, y, w, 44);
            rect.gameObject.SetActive(false);
            var bg = Skin(rect, RightPanel + "PassiveDetailFilterPanel/[Rect]CG/[Layout]Filters/[Script]PassiveSearchFilter/InputField (TMP)", 0, 0, w, 44);
            bg.raycastTarget = true;
            Skin(rect, LeftFrames + "[Rect]Lower/[Image]CenterFrame", -5, -3, w + 10, 50);
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            var viewport = Box(rect, "Text Area", 14, 3, w - 28, 38);
            viewport.gameObject.AddComponent<RectMask2D>();
            var placeholder = Label(viewport, hint, 0, 0, w - 28, 38, 21, Muted);
            FitLine(placeholder, 16);
            var content = Label(viewport, "", 0, 0, w - 28, 38, 21, Paper);
            content.enableWordWrapping = false;
            input.textViewport = viewport;
            input.textComponent = content;
            input.placeholder = placeholder;
            input.fontAsset = font;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            input.characterLimit = limit;
            rect.gameObject.SetActive(true);
            return input;
        }

        protected static void Retire(Transform root)
        {
            if (root == null) return;
            root.gameObject.SetActive(false);
            Destroy(root.gameObject);
        }
    }

    internal sealed partial class MenuWindow : PageWorkbenchPanel
    {
        private UIEquipDeckCardSlot cardTemplate;

        private UIEquipDeckCardSlot CardFace(Transform parent, float x, float y, float scale)
        {
            var slot = NativePageWidgets.CardFace(cardTemplate, parent, x, y, scale);
            SetCardTitleFont(NativeCardPreview.TitleOf(slot));
            return slot;
        }
    }

    internal sealed class MenuCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        internal Action<bool, PointerEventData> Preview;
        public void OnPointerEnter(PointerEventData data) { Preview?.Invoke(true, data); }
        public void OnPointerExit(PointerEventData data) { Preview?.Invoke(false, data); }
        public void OnSelect(BaseEventData data) { if (UIControlManager.isControllerInput) Preview?.Invoke(true, null); }
        public void OnDeselect(BaseEventData data) { if (UIControlManager.isControllerInput) Preview?.Invoke(false, null); }
    }
}


