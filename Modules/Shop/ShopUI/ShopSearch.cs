using System;
using System.Linq;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPLibraryShop
{
    internal sealed class ShopSearch : MonoBehaviour
    {
        private const int GradeCount = 7;
        private readonly Image[] selectionMarks = new Image[GradeCount];
        private TMP_InputField input;
        private TextMeshProUGUI gradeLabel;
        private RectTransform grades;
        private Button reset;
        private Action changed;
        private string query = "";
        private int chapter, hoveredChapter;
        private float inputWidth, symbolInputWidth;
        private bool sourceActive, symbols;
        internal Action ResetSource;
        private int escapeFrame = -1;

        internal bool IsActive => (!symbols && chapter != 0) || query.Length > 0;
        internal bool IsTyping => input.isFocused;

        internal static ShopSearch Create(Transform parent, float x, float y, float width, float height, Action changed)
        {
            var bar = ShopSkin.Box(parent, "BEPLibraryShop.Search", x, y, width, height);
            var search = bar.gameObject.AddComponent<ShopSearch>();
            search.changed = changed;
            float step = height * 1.13f;
            float captionWidth = Mathf.Min(width * .18f, 210);
            float resetWidth = height * 2.5f;
            float fieldWidth = width - captionWidth - GradeCount * step - resetWidth - 28;
            search.BuildInput(bar, fieldWidth, height);
            search.symbolInputWidth = width - resetWidth - 12;
            search.grades = ShopSkin.Box(bar, "Threat levels", 0, 0, width, height);
            search.gradeLabel = ShopSkin.Label(search.grades, "", fieldWidth + 10, 0, captionWidth, height, 23, ShopSkin.Paper);
            float start = fieldWidth + 12 + captionWidth;
            for (int i = 0; i < GradeCount; i++)
                search.BuildGrade(search.grades, i + 1, start + step * i, step, height);
            search.reset = ShopSkin.Action(bar, "Reset", ShopText.Get("ResetFilters"), width - resetWidth, 2,
                resetWidth, height - 4, search.ResetFilters, out var resetText);
            resetText.enableWordWrapping = false;
            resetText.fontSize = resetText.fontSizeMax = 22;
            search.UpdateControls();
            return search;
        }

        private void BuildInput(RectTransform bar, float width, float height)
        {
            inputWidth = width;
            var rect = ShopSkin.Box(bar, "Query", 0, 2, width, height - 4);
            rect.gameObject.SetActive(false);
            var native = UI.UIController.Instance.GetUIPanel(UIPanelType.Page).GetComponentInChildren<UISearchFilterPanel>(true);
            input = ShopSkin.TextField(rect, native != null ? height : 12, 12, TextAlignmentOptions.MidlineLeft);
            if (native != null)
            {
                var source = (Image)typeof(UISearchFilterPanel).Field("searchImage").GetValue(native);
                var icon = ShopSkin.Box(rect, "Search icon", 4, 5, height - 14, height - 14).gameObject.AddComponent<Image>();
                icon.sprite = source.sprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.color = ShopSkin.Paper;
            }
            var viewport = input.textViewport;
            var hint = ShopSkin.Label(viewport, ShopText.Get("SearchPages"), 0, 0,
                viewport.rect.width, viewport.rect.height, 22, ShopSkin.Gold, TextAlignmentOptions.MidlineLeft);
            input.placeholder = hint;
            StretchWidth((RectTransform)input.targetGraphic.transform);
            StretchWidth((RectTransform)rect.Find("Underline"));
            StretchWidth(viewport);
            StretchWidth(input.textComponent.rectTransform);
            StretchWidth(hint.rectTransform);
            input.onValueChanged.AddListener(value =>
            {
                query = value.Trim();
                UpdateControls();
                changed();
            });
            input.onEndEdit.AddListener(_ =>
            {
                if (input.wasCanceled || Input.GetKeyDown(KeyCode.Escape)) escapeFrame = Time.frameCount;
            });
            rect.gameObject.SetActive(true);
        }

        private static void StretchWidth(RectTransform child)
        {
            float width = child.rect.width;
            child.anchorMax = new Vector2(1, child.anchorMax.y);
            child.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        internal void SetSourceFilter(bool shown, bool active, bool battleSymbols)
        {
            sourceActive = shown && active;
            symbols = battleSymbols;
            grades.gameObject.SetActive(!symbols);
            if (symbols) hoveredChapter = 0;
            var box = (RectTransform)input.transform;
            float inset = shown ? 332 : 0;
            box.anchoredPosition = new Vector2(inset, box.anchoredPosition.y);
            box.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, (symbols ? symbolInputWidth : inputWidth) - inset);
            UpdateControls();
        }

        private void BuildGrade(RectTransform bar, int grade, float x, float width, float height)
        {
            var rect = ShopSkin.Box(bar, "Grade " + grade, x, 0, width, height);
            rect.gameObject.AddComponent<Image>().color = Color.clear;
            var button = rect.gameObject.AddComponent<Button>();
            var emblem = ShopSkin.Box(rect, "Icon", 0, -2, width, height + 2).gameObject.AddComponent<Image>();
            emblem.sprite = AccessoryVisual.GradeIcon(grade);
            emblem.preserveAspect = true;
            emblem.raycastTarget = false;
            button.targetGraphic = emblem;
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = ShopSkin.Paper;
            colors.highlightedColor = Color.white;
            button.colors = colors;
            var mark = ShopSkin.Box(rect, "Selected", 0, -2, width, height + 2).gameObject.AddComponent<Image>();
            mark.sprite = UISpriteDataManager.instance._bookGradeFilterIcon[grade - 1].iconGlow;
            mark.color = UIColorManager.Manager.GetUIColor(UIColor.Highlighted);
            mark.preserveAspect = true;
            mark.raycastTarget = false;
            selectionMarks[grade - 1] = mark;
            button.onClick.AddListener(() =>
            {
                chapter = chapter == grade ? 0 : grade;
                UpdateControls();
                changed();
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
            });
            var hover = rect.gameObject.AddComponent<ShopGradeHover>();
            hover.Show = show =>
            {
                if (!show && hoveredChapter != grade) return;
                hoveredChapter = show ? grade : 0;
                UpdateGradeLabel();
            };
        }

        private void UpdateGradeLabel()
        {
            int shown = hoveredChapter != 0 ? hoveredChapter : chapter;
            gradeLabel.text = shown == 0 ? ShopText.Get("DangerLevel") : TextDataModel.GetText("ui_maintitle_citystate_" + shown);
        }

        private void UpdateControls()
        {
            UpdateGradeLabel();
            for (int i = 0; i < selectionMarks.Length; i++) selectionMarks[i].enabled = chapter == i + 1;
            reset.interactable = IsActive || sourceActive || input.text.Length > 0;
        }

        private void ResetFilters()
        {
            input.SetTextWithoutNotify("");
            query = "";
            if (!symbols) chapter = 0;
            if (sourceActive) ResetSource?.Invoke();
            UpdateControls();
            changed();
        }

        internal bool ConsumeEscape()
        {
            if (escapeFrame == Time.frameCount) return true;
            if (!IsTyping) return false;
            escapeFrame = Time.frameCount;
            input.DeactivateInputField();
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject == input.gameObject)
                events.SetSelectedGameObject(null);
            return true;
        }

        private bool Contains(string value) => value != null && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

        internal bool Matches(AccessoryDef accessory) =>
            (chapter == 0 || chapter == accessory.Chapter) &&
            (query.Length == 0 || Contains(accessory.Name) || Contains(accessory.Description));

        internal bool Matches(ShopItem item)
        {
            if (!IsActive) return true;
            if (item.Symbol != null) return Contains(item.Symbol.GetName()) || Contains(item.Symbol.GiftDesc);
            if (item.Accessory != null) return Matches(item.Accessory);
            if (chapter != 0 && chapter != (item.Card?.Chapter ?? item.Book.Chapter)) return false;
            if (query.Length == 0 || Contains(ShopPreview.NameOf(item))) return true;
            if (item.Card != null)
            {
                var abilities = Singleton<BattleCardAbilityDescXmlList>.Instance;
                return Contains(abilities.GetAbilityDescString(item.Card)) ||
                    item.Card.DiceBehaviourList.Any(die => Contains(abilities.GetAbilityDesc(die)));
            }
            if (item.Book.Desc?.Any(Contains) == true) return true;
            foreach (var id in item.Book.EquipEffect.PassiveList)
            {
                var passive = Singleton<PassiveXmlList>.Instance.GetData(id);
                if (passive != null && MatchesPassive(new BookPassiveInfo { passive = passive })) return true;
            }
            return false;
        }

        private bool MatchesPassive(BookPassiveInfo passive) => Contains(passive.name) || Contains(passive.desc);
    }

    internal sealed class ShopGradeHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        internal Action<bool> Show;
        public void OnPointerEnter(PointerEventData data) => Show(true);
        public void OnPointerExit(PointerEventData data) => Show(false);
        public void OnSelect(BaseEventData data) { if (UIControlManager.isControllerInput) Show(true); }
        public void OnDeselect(BaseEventData data) { if (UIControlManager.isControllerInput) Show(false); }
    }
}
