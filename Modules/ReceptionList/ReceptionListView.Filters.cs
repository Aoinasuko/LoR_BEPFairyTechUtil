using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.ReceptionList
{
    public sealed partial class ReceptionListView
    {
        private const float ResultsTop = 218f;
        private const int GradeCount = 7;
        private readonly Button[] grades = new Button[GradeCount];
        private readonly Image[] marks = new Image[GradeCount];
        private TMP_InputField queryField;
        private Button reset;
        private TextMeshProUGUI gradeName, resultCount;
        private string query = "", unfilteredKey;
        private int danger, hoveredGrade;
        private float unfilteredOffset;
        private bool Filtering => danger != 0 || query.Length != 0;

        private void BuildFilters()
        {
            var bar = Box(drawer, "Filters", 19, 79, DrawerWidth - 38, ResultsTop - 79);
            float width = bar.rect.width;
            BuildQuery(bar, width - 98);

            var clear = Box(bar, "Reset", width - 92, 0, 92, 42);
            reset = MakeButton(clear, Art(clear, rowFrame, 0, 0, 92, 42, Color.white));
            Label(clear, Local("リセット", "Reset", "초기화", "重置"), 3, 0, 86, 42, 19, Paper, TextAlignmentOptions.Center);
            reset.onClick.AddListener(() =>
            {
                queryField.SetTextWithoutNotify("");
                ApplyFilters("", 0);
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
            });

            float step = width / GradeCount;
            for (int i = 0; i < GradeCount; i++) BuildGrade(bar, i + 1, step);
            gradeName = Label(bar, "", 5, 98, width - 120, 32, 19, Gold);
            resultCount = Label(bar, "", width - 115, 98, 110, 32, 18, Paper, TextAlignmentOptions.Right);
            var rule = Box(bar, "Rule", 3, 132, width - 6, 1).gameObject.AddComponent<Image>();
            rule.color = new Color32(127, 98, 62, 255);
            rule.raycastTarget = false;
        }

        private void BuildQuery(RectTransform bar, float width)
        {
            // TMP requires the viewport and text references before its first OnEnable.
            var rect = Box(bar, "Query", 0, 0, width, 42);
            rect.gameObject.SetActive(false);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = new Color32(44, 35, 28, 255);
            var line = Box(rect, "Underline", 0, 40, width, 2).gameObject.AddComponent<Image>();
            line.color = Gold;
            line.raycastTarget = false;
            var page = UI.UIController.Instance.GetUIPanel(UIPanelType.Page);
            var native = page.GetComponentInChildren<UISearchFilterPanel>(true);
            var icon = native ? typeof(UISearchFilterPanel).Field("searchImage")?.GetValue(native) as Image : null;
            if (icon) Art(rect, icon.sprite, 6, 7, 28, 28, Gold, true);
            float left = icon ? 39 : 9;
            var area = Box(rect, "Text Area", left, 1, width - left - 8, 38);
            area.gameObject.AddComponent<RectMask2D>();
            var text = Label(area, "", 0, 0, area.rect.width, 38, 22, Paper, TextAlignmentOptions.MidlineLeft);
            text.enableWordWrapping = text.enableAutoSizing = false;
            text.overflowMode = TextOverflowModes.Overflow;
            var hint = Label(area, Local("接待名・MOD名で検索", "Reception or mod name", "접대명 또는 모드명", "搜索接待或模组名"),
                0, 0, area.rect.width, 38, 19, Gold, TextAlignmentOptions.MidlineLeft);
            queryField = rect.gameObject.AddComponent<TMP_InputField>();
            queryField.targetGraphic = background;
            queryField.textViewport = area;
            queryField.textComponent = text;
            queryField.fontAsset = text.font;
            queryField.pointSize = 22;
            queryField.placeholder = hint;
            queryField.lineType = TMP_InputField.LineType.SingleLine;
            queryField.richText = false;
            queryField.restoreOriginalTextOnEscape = false;
            queryField.onValueChanged.AddListener(value => ApplyFilters(value.Trim(), danger));
            queryField.onEndEdit.AddListener(_ =>
            {
                if (queryField.wasCanceled || Input.GetKeyDown(KeyCode.Escape)) escapeFrame = Time.frameCount;
            });
            rect.gameObject.SetActive(true);
        }

        private void BuildGrade(RectTransform bar, int grade, float step)
        {
            int index = grade - 1;
            var rect = Box(bar, "Grade " + grade, step * index, 47, step, 52);
            var icons = UISpriteDataManager.instance._bookGradeFilterIcon;
            var sprite = index < icons.Count ? icons[index] : null;
            var emblem = Art(rect, sprite?.icon, 2, 1, step - 4, 49, Color.white, true);
            if (!emblem.sprite)
                Label(rect, grade.ToString(), 0, 0, step, 49, 24, Paper, TextAlignmentOptions.Center);
            var button = grades[index] = MakeButton(rect, emblem);
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = Paper;
            colors.highlightedColor = Color.white;
            button.colors = colors;
            var mark = marks[index] = Art(rect, sprite?.iconGlow, 2, 1, step - 4, 49,
                UIColorManager.Manager.GetUIColor(UIColor.Highlighted), true);
            var underline = Box(mark.transform, "Selected", 6, 48, step - 16, 3).gameObject.AddComponent<Image>();
            underline.color = Gold;
            underline.raycastTarget = false;
            button.onClick.AddListener(() =>
            {
                ApplyFilters(query, danger == grade ? 0 : grade);
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
            });
            rect.gameObject.AddComponent<GradeHint>().Show = show =>
            {
                if (!show && hoveredGrade != grade) return;
                hoveredGrade = show ? grade : 0;
                UpdateGradeName();
            };
        }

        private void ApplyFilters(string text, int grade)
        {
            if (text == query && grade == danger) return;
            CancelSelection();
            if (!Filtering)
            {
                unfilteredKey = expandedKey;
                unfilteredOffset = content.anchoredPosition.y;
            }
            query = text;
            danger = grade;
            expandedKey = Filtering ? null : unfilteredKey;
            savedOffset = Filtering ? 0 : unfilteredOffset;
            Rebuild(null, 0, keepFocus: true);
        }

        private void UpdateGradeName()
        {
            int grade = hoveredGrade != 0 ? hoveredGrade : danger;
            gradeName.text = grade == 0 ? Local("すべての危険度", "All danger levels", "모든 위험 등급", "全部危险等级")
                : TextDataModel.GetText("ui_maintitle_citystate_" + grade);
        }

        private void UpdateFilters(int count)
        {
            UpdateGradeName();
            resultCount.text = string.Format(Local("{0} 件", "{0} found", "{0}개", "{0} 项"), count);
            var first = buttons.Count > 0 ? buttons[0] : null;
            var active = grades[Mathf.Max(0, danger - 1)];
            toggle.navigation = Links(null, queryField);
            queryField.navigation = Links(toggle, active, null, reset);
            reset.navigation = Links(toggle, grades[GradeCount - 1], queryField);
            for (int i = 0; i < grades.Length; i++)
            {
                marks[i].gameObject.SetActive(danger == i + 1);
                grades[i].navigation = Links(i < 5 ? (Selectable)queryField : reset, first,
                    i > 0 ? grades[i - 1] : null, i + 1 < grades.Length ? grades[i + 1] : null);
            }
        }

        private static Navigation Links(Selectable up, Selectable down, Selectable left = null, Selectable right = null)
            => new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down,
                selectOnLeft = left, selectOnRight = right };

        // Unity can end editing either before or after the native Esc handler.
        private static int escapeFrame = -1;

        [HarmonyPatch(typeof(UIPopupWindowManager), nameof(UIPopupWindowManager.OnESC))]
        private static class SearchEscape
        {
            private static bool Prefix()
            {
                if (escapeFrame == Time.frameCount) return false;
                var selection = EventSystem.current?.currentSelectedGameObject;
                var view = selection ? selection.GetComponentInParent<ReceptionListView>() : null;
                if (!view || !view.queryField.isFocused || ModalOpen()) return true;
                escapeFrame = Time.frameCount;
                if (string.IsNullOrEmpty(Input.compositionString)) view.queryField.DeactivateInputField();
                return false;
            }
        }
    }

    internal sealed class GradeHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        internal System.Action<bool> Show;
        public void OnPointerEnter(PointerEventData data) => Show(true);
        public void OnPointerExit(PointerEventData data) => Show(false);
        public void OnSelect(BaseEventData data) { if (UIControlManager.isControllerInput) Show(true); }
        public void OnDeselect(BaseEventData data) { if (UIControlManager.isControllerInput) Show(false); }
    }
}
