using System;
using System.Globalization;
using System.Linq;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.FavoriteFolder
{
    internal sealed class FolderPicker : MonoBehaviour
    {
        private static readonly Color Gold = new Color32(235, 188, 111, 255);
        private static readonly Color Muted = new Color32(177, 157, 127, 255);
        private static readonly Color Cyan = new Color32(34, 255, 228, 255);
        private static readonly Color Ink = new Color32(21, 18, 17, 255);
        private static int closedFrame = -1;
        private static FolderPicker current;
        internal static bool IsOpen => current;
        internal static bool BlockInput => current || closedFrame == Time.frameCount;

        private readonly TMP_InputField[] names = new TMP_InputField[Favorites.Count];
        private readonly Image[] marks = new Image[Favorites.Count];
        private readonly TextMeshProUGUI[] numbers = new TextMeshProUGUI[Favorites.Count];
        private GameObject nativeButtons, previousSelection;
        private bool nativeVisible;
        private RectTransform board;
        private TextMeshProUGUI hint, remove;
        private LorId page;
        private int instance, selected;

        private static string T(string jp, string en) => Favorites.Japanese ? jp : en;

        internal static bool Open(LorId id, int instance, string pageName, int selected)
        {
            var manager = SingletonBehavior<UIPopupWindowManager>.Instance;
            var panel = (UIEscPanel)manager.popupPanels[(int)UIPopupType.Esc];
            var prior = EventSystem.current?.currentSelectedGameObject;
            manager.OpenUI(UIPopupType.Esc);
            try
            {
                var root = Box(panel.transform, "BEPFTU.FavoriteFolder", 0, 0, 0, 0);
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .78f);
                current = root.gameObject.AddComponent<FolderPicker>();
                current.previousSelection = prior;
                current.page = id;
                current.instance = instance;
                current.Build(panel, pageName, selected);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[BEPFTU.FavoriteFolder] " + e);
                Close();
                return false;
            }
        }

        internal static void Close() => SingletonBehavior<UIPopupWindowManager>.Instance.CloseUI(UIPopupType.Esc);

        private void OnDisable()
        {
            current = null;
            closedFrame = Time.frameCount;
            if (nativeButtons) nativeButtons.SetActive(nativeVisible);
            if (EventSystem.current && !EventSystem.current.alreadySelecting)
                EventSystem.current.SetSelectedGameObject(previousSelection && previousSelection.activeInHierarchy ? previousSelection : null);
            if (gameObject.activeSelf) gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Build(UIEscPanel panel, string pageName, int folder)
        {
            var native = panel.buttons[0].transform;
            nativeButtons = native.parent.gameObject;
            nativeVisible = nativeButtons.activeSelf;
            nativeButtons.SetActive(false);
            var nameSkin = UI.UIController.Instance.GetUIPanel(UIPanelType.Page)
                .GetComponentInChildren<UIDeckInfoPopup>(true).transform.Find("[Image]NameEdit");
            board = Box(transform, "Picker", 0, 0, 1080, 760);
            OnRectTransformDimensionsChange();
            board.gameObject.AddComponent<Image>().color = new Color32(139, 110, 68, 255);
            Box(board, "Inset", 0, 0, 1076, 756).gameObject.AddComponent<Image>().color = Ink;
            Label(board, T("お気に入りフォルダ", "Favorite folders"), 0, 319, 980, 64, 44, Gold);
            Box(board, "Rule", 0, 269, 980, 2).gameObject.AddComponent<Image>().color = Gold;
            string type = instance == 0 ? T("バトルページ", "Combat Page") : T("コアページ", "Key Page");
            Label(board, type + "   /   " + pageName, 0, 221, 960, 55, 32, Color.white);
            for (int i = 0; i < Favorites.Count; i++)
            {
                int number = i + 1;
                var row = Box(board, "Row" + number, i < 5 ? -251 : 251, 141 - 76 * (i % 5), 478, 60);
                var button = Box(row, "Folder" + number, -189, 0, 100, 54);
                marks[i] = button.gameObject.AddComponent<Image>();
                Bind(button, () => SelectFolder(number));
                numbers[i] = Label(button, number.ToString("00", CultureInfo.InvariantCulture), 0, 0, 92, 50, 32, Gold);
                names[i] = NameField(row, nameSkin, number);
            }
            hint = Label(board, T("番号を選んで保存します。フォルダ名は各欄で編集できます。",
                "Choose a number and save. Click a name to edit it."), 0, -224, 990, 46, 26, Muted);
            Footer(native, "Cancel", T("キャンセル", "Cancel"), -335, Close);
            remove = Footer(native, "Remove", T("登録しない", "No folder"), 0, () => SelectFolder(0));
            Footer(native, "Save", T("保存", "Save"), 335, Save).color = Gold;
            SelectFolder(folder);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!board) return;
            var size = ((RectTransform)transform).rect.size;
            if (size.x > 0 && size.y > 0)
                board.localScale = Vector3.one * Mathf.Min(1f, Mathf.Min(size.x / 1120, size.y / 800));
        }

        private void SelectFolder(int number)
        {
            selected = number;
            remove.color = number == 0 ? Cyan : Color.white;
            for (int i = 0; i < marks.Length; i++)
            {
                bool active = i + 1 == number;
                marks[i].color = active ? Cyan : (Color)new Color32(68, 51, 34, 255);
                numbers[i].color = active ? Ink : Gold;
            }
        }

        private void Save()
        {
            if (!Favorites.TrySave(page, instance, selected, names.Select(field => field.text).ToArray()))
            {
                hint.color = Gold;
                hint.text = T("保存できませんでした。フォルダ名と保存先を確認してください。",
                    "Could not save. Check the folder names and save location.");
                return;
            }
            Close();
            KeyPages.Refresh();
            CombatPages.Refresh();
        }

        private static TMP_InputField NameField(Transform row, Transform skin, int number)
        {
            var rect = Box(row, "Name" + number, 58, 0, 362, 54);
            rect.gameObject.SetActive(false);
            var hit = rect.gameObject.AddComponent<Image>();
            hit.color = Color.black;
            var frame = Art(rect, skin, 0, 362, 54);
            frame.pixelsPerUnitMultiplier *= 80f / 54;
            var quill = Art(rect, skin.Find("[Button]ApplyNameButton"), 151, 42, 42);
            quill.color = Cyan;
            quill.preserveAspect = true;
            var viewport = Box(rect, "Text area", -19, 0, 286, 48);
            viewport.gameObject.AddComponent<RectMask2D>();
            var placeholder = Label(viewport, Favorites.DefaultName, 0, 0, 286, 48, 25, Muted);
            var text = Label(viewport, "", 0, 0, 286, 48, 26, Color.white);
            text.enableAutoSizing = false;
            text.overflowMode = TextOverflowModes.Overflow;
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = hit;
            input.transition = Selectable.Transition.None;
            input.textViewport = viewport;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.fontAsset = text.font;
            input.richText = false;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = Favorites.MaxNameLength;
            input.customCaretColor = true;
            input.caretColor = Cyan;
            input.caretWidth = 2;
            input.selectionColor = new Color(Cyan.r, Cyan.g, Cyan.b, .28f);
            input.onSelect.AddListener(_ => text.color = Cyan);
            input.onDeselect.AddListener(_ => text.color = Color.white);
            input.text = Favorites.Name(number);
            rect.gameObject.SetActive(true);
            return input;
        }

        private TextMeshProUGUI Footer(Transform skin, string name, string caption, int x, Action action)
        {
            var rect = Box(board, name, x, -305, 270, 62);
            Art(rect, skin.Find("[Image]Bg"), 0, 270, 62).raycastTarget = true;
            Bind(rect, action, Art(rect, skin.Find("[Image]TitleFrame"), 0, 270, 62));
            return Label(rect, caption, 0, 0, 250, 58, 30, Color.white);
        }

        private static void Bind(RectTransform rect, Action action, Image glow = null)
        {
            var button = rect.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = glow ? glow : rect.GetComponent<Image>();
            var colors = button.colors;
            colors.normalColor = glow ? Color.clear : Color.white;
            colors.highlightedColor = glow ? Color.white : new Color(1.7f, 1.7f, 1.7f);
            colors.selectedColor = colors.normalColor;
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                if (!current || UIAlarmPopup.instance.IsOpened()) return;
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
                action();
            });
        }

        private static Image Art(Transform parent, Transform source, int x, int w, int h)
        {
            var template = source.GetComponent<Image>();
            var art = Box(parent, source.name, x, 0, w, h).gameObject.AddComponent<Image>();
            art.sprite = template.sprite;
            art.type = template.type;
            art.color = template.color;
            art.pixelsPerUnitMultiplier = template.pixelsPerUnitMultiplier;
            art.raycastTarget = false;
            return art;
        }

        private static TextMeshProUGUI Label(Transform parent, string caption, int x, int y, int w, int h, int size, Color color)
        {
            var label = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.rectTransform.sizeDelta = new Vector2(w, h);
            SingletonBehavior<LocalizedFontSetter>.Instance.SetLocalizedFont(label, FontType.FONT_BODY);
            label.color = color;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * .65f;
            label.enableAutoSizing = true;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.richText = false;
            label.parseCtrlCharacters = false;
            label.text = caption;
            return label;
        }

        private static RectTransform Box(Transform parent, string name, int x, int y, int w, int h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
