using System;
using System.Globalization;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.BattlePageDescSize
{
    internal sealed class SizeMenu : MonoBehaviour
    {
        private const float TrackWidth = 620;
        private static readonly Color Gold = new Color32(235, 188, 111, 255);
        private GameObject nativeButtons, previousSelection;
        private bool nativeVisible;
        private RectTransform board, bounds;
        private TextMeshProUGUI template, value, hint;
        private Image background, highlight;
        private Slider slider;
        private Button smaller, larger;
        private PagePreview preview;
        private int inputFrame;

        private static string T(string jp, string en) => TextDataModel.CurrentLanguage == "jp" ? jp : en;

        internal static void Open()
        {
            var manager = SingletonBehavior<UIPopupWindowManager>.Instance;
            if (!manager || manager.AllCheckOpen() || UIAlarmPopup.instance.IsOpened()) return;
            var panel = (UIEscPanel)manager.popupPanels[(int)UIPopupType.Esc];
            var prior = EventSystem.current?.currentSelectedGameObject;
            manager.OpenUI(UIPopupType.Esc);
            try
            {
                var root = Box(panel.transform, "BEPFTU.BattlePageDescSize", 0, 0, 0, 0);
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .8f);
                root.gameObject.AddComponent<SizeMenu>().Build(panel, prior);
            }
            catch
            {
                manager.CloseUI(UIPopupType.Esc);
                throw;
            }
        }

        private static void Close() => SingletonBehavior<UIPopupWindowManager>.Instance.CloseUI(UIPopupType.Esc);

        private void OnDisable()
        {
            if (nativeButtons) nativeButtons.SetActive(nativeVisible);
            if (EventSystem.current && !EventSystem.current.alreadySelecting)
                EventSystem.current.SetSelectedGameObject(previousSelection && previousSelection.activeInHierarchy ? previousSelection : null);
            if (gameObject.activeSelf) gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Build(UIEscPanel panel, GameObject prior)
        {
            previousSelection = prior;
            var native = panel.buttons[0];
            template = native.GetComponentInChildren<TextMeshProUGUI>(true);
            background = native.transform.Find("[Image]Bg").GetComponent<Image>();
            highlight = native.transform.Find("[Image]TitleFrame").GetComponent<Image>();
            nativeButtons = native.transform.parent.gameObject;
            nativeVisible = nativeButtons.activeSelf;
            nativeButtons.SetActive(false);

            board = Box(transform, "Settings", 0, 0, 1240, 970);
            OnRectTransformDimensionsChange();
            board.gameObject.AddComponent<Image>().color = new Color32(139, 110, 68, 255);
            Box(board, "Inset", 0, 0, 1236, 966).gameObject.AddComponent<Image>().color = new Color32(21, 18, 17, 255);
            Label(board, T("バトルページ説明サイズ", "Combat Page description size"), 0, 430, 1120, 64, 43).color = Gold;
            Box(board, "Rule", 0, 380, 1140, 2).gameObject.AddComponent<Image>().color = Gold;
            bounds = Box(board, "Preview", 0, 98, 1180, 544);
            bounds.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            Box(bounds, "Divider", -60, 0, 1, 420).gameObject.AddComponent<Image>().color = new Color32(99, 85, 68, 255);
            Label(bounds, T("標準表示  1.0 倍", "Original  1.0×"), -315, -310, 460, 56, 34);

            value = Label(board, "", 255, -212, 580, 56, 36);
            value.color = Gold;
            hint = Label(board, T("左右キーまたはドラッグで調整", "Drag or use the left and right arrow keys."), 0, -330, 520, 34, 24);
            smaller = Choice("-", -415, -282, 95, () => slider.value--);
            larger = Choice("+", 415, -282, 95, () => slider.value++);
            var cancel = Choice(T("キャンセル", "Cancel"), -340, -415, 250, Close);
            var reset = Choice(T("初期値に戻す", "Reset to default"), 0, -415, 290, () => slider.value = SizeSettings.Default);
            var save = Choice(T("保存", "Save"), 340, -415, 250, Save);
            BuildSlider();
            slider.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = save, selectOnDown = save };
            cancel.navigation = Footer(save, reset);
            reset.navigation = Footer(cancel, save);
            save.navigation = Footer(reset, cancel);
            Refresh(slider.value);
            if (EventSystem.current && !EventSystem.current.alreadySelecting) slider.Select();
        }

        private Navigation Footer(Button left, Button right) => new Navigation
        {
            mode = Navigation.Mode.Explicit, selectOnUp = slider, selectOnDown = slider,
            selectOnLeft = left, selectOnRight = right
        };

        private void BuildSlider()
        {
            var track = Box(board, "Scale", 0, -282, TrackWidth, 56);
            track.gameObject.AddComponent<Image>().color = Color.clear;
            var line = Box(track, "Track", 0, 0, TrackWidth, 6);
            line.gameObject.AddComponent<Image>().color = new Color32(99, 85, 68, 255);
            var fill = Box(line, "Fill", 0, 0, 0, 0);
            fill.gameObject.AddComponent<Image>().color = Gold;
            var handle = Box(Box(track, "Handle area", 0, 0, TrackWidth, 36), "Handle", 0, 0, 20, 0);
            var marker = handle.gameObject.AddComponent<Image>();
            marker.color = Gold;
            slider = track.gameObject.AddComponent<Slider>();
            slider.targetGraphic = marker;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.wholeNumbers = true;
            slider.maxValue = SizeSettings.Max;
            slider.minValue = SizeSettings.Min;
            slider.value = SizeSettings.Tenths;
            slider.onValueChanged.AddListener(Refresh);
            Label(board, "1.0", -TrackWidth / 2, -330, 95, 40, 24);
            Label(board, "2.0", TrackWidth / 2, -330, 95, 40, 24);
        }

        private void Refresh(float tenths)
        {
            inputFrame = Time.frameCount;
            smaller.interactable = tenths > SizeSettings.Min;
            larger.interactable = tenths < SizeSettings.Max;
            float scale = tenths / 10f;
            value.text = T("プレビュー  ", "Preview  ") + scale.ToString("0.0", CultureInfo.InvariantCulture) + T(" 倍", "×");
            if (!bounds.gameObject.activeSelf) return;
            try
            {
                if (preview == null) preview = new PagePreview(bounds);
                preview.Show(scale);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BEPFTU.BattlePageDescSize] Preview unavailable. " + e);
                bounds.gameObject.SetActive(false);
                value.rectTransform.anchoredPosition = Vector2.down * 212;
                Label(board, T("プレビューを表示できません。", "Preview unavailable."), 0, 90, 920, 54, 28);
            }
        }

        private void Save()
        {
            if (SizeSettings.TrySave((int)slider.value)) Close();
            else hint.text = T("設定を保存できませんでした。", "Could not save the setting.");
        }

        // The mouse input profile leaves arrow keys unbound. A mapped slider
        // movement or button submission may already have run this frame.
        private void LateUpdate()
        {
            if (inputFrame == Time.frameCount || UIAlarmPopup.instance.IsOpened()) return;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) slider.value--;
            else if (Input.GetKeyDown(KeyCode.RightArrow)) slider.value++;
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Save();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!board) return;
            var size = ((RectTransform)transform).rect.size;
            if (size.x > 0 && size.y > 0)
                board.localScale = Vector3.one * Mathf.Min(1f, Mathf.Min(size.x / 1280, size.y / 1010));
        }

        private Button Choice(string caption, float x, float y, float width, Action action)
        {
            var rect = Box(board, caption, x, y, width, 62);
            Frame(rect, background);
            var glow = Frame(Box(rect, "Highlight", 0, 0, width, 62), highlight);
            glow.raycastTarget = false;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = glow;
            var colors = button.colors;
            colors.normalColor = colors.disabledColor = Color.clear;
            colors.highlightedColor = colors.selectedColor = Color.white;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                if (!isActiveAndEnabled || UIAlarmPopup.instance.IsOpened()) return;
                inputFrame = Time.frameCount;
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
                action();
            });
            Label(rect, caption, 0, 0, width - 20, 58, 30);
            return button;
        }

        private static Image Frame(RectTransform rect, Image source)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = source.sprite;
            image.type = source.type;
            image.color = source.color;
            image.material = source.material;
            return image;
        }

        private TextMeshProUGUI Label(Transform parent, string caption, float x, float y, float width, float height, float size)
        {
            var text = Box(parent, "Label", x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            text.rectTransform.sizeDelta = new Vector2(width, height);
            text.font = template.font;
            text.fontSharedMaterial = template.fontSharedMaterial;
            text.color = template.color;
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = size * .65f;
            text.enableAutoSizing = true;
            text.enableWordWrapping = false;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.text = caption;
            return text;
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
    }
}
