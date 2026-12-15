using System;
using System.Globalization;
using System.Linq;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed partial class CoreFusionWindow
    {
        private static readonly BehaviourDetail[] DamageTypes =
            { BehaviourDetail.Slash, BehaviourDetail.Penetrate, BehaviourDetail.Hit };
        private static readonly UIBookStatsIconType[] ResistanceIcons =
        {
            UIBookStatsIconType.ResistSlash, UIBookStatsIconType.ResistPenetrate, UIBookStatsIconType.ResistHit,
            UIBookStatsIconType.BRSlash, UIBookStatsIconType.BRPenetrate, UIBookStatsIconType.BRHit
        };
        private static readonly AccessTools.FieldRef<UIAlarmPopup, TextMeshProUGUI> ConfirmationText =
            typeof(UIAlarmPopup).FieldRefAccess<TextMeshProUGUI>("txt_alarm");

        private string fusionName = "";
        private TMP_InputField fusionNameInput;
        private bool showMaterialSkills;
        private ScrollRect sourceScroll, resultScroll;
        private readonly float[] sourcePositions = { 1f, 1f };
        private float resultPosition = 1f;
        private readonly int[] sourcePages = new int[2];
        private int resultPage;
        private Button fuse;
        private TextMeshProUGUI budgetLabel, notice;
        private RectTransform sourceTabs;

        private void ResetEditor()
        {
            fusionName = "";
            showMaterialSkills = false;
            sourcePositions[0] = sourcePositions[1] = resultPosition = 1f;
            sourcePages[0] = sourcePages[1] = resultPage = 0;
        }

        private void DrawEditor()
        {
            var resistances = Column(panels, "Resistances", "FusionTransfer", 0, 424);
            var transfers = Box(resistances, "Transfer choices", 0, 0, 424, 757);
            DrawTransfers(transfers);
            var inventory = (UIEquipPageInventoryPanel)controller.GetUIPanel(UIPanelType.ItemList);
            var template = inventory.EquipPagePreviewPanel.GetComponentInChildren<UILibrarianEquipInfoSlot>(true);
            LoadEditorPassives();
            DrawSourceSkills(Column(panels, "Passive source", "FusionChoosePassives", 434, 554), template);
            DrawResultSkills(Column(panels, "Completed page preview", "FusionPreview", 998, 618), template);

            notice = Label(footer, "", 18, 2, 972, 72, 23, Paper);
            notice.overflowMode = TextOverflowModes.Ellipsis;
            ActionButton(footer, "UiBack", 1018, 8, 232, 65, BackToIngredients);
            fuse = ActionButton(footer, "FusionEditFuse", 1264, 8, 332, 65, AskToFuse);
            RefreshSkills();
        }

        private void RememberScroll()
        {
            if (sourceScroll != null) sourcePositions[showMaterialSkills ? 1 : 0] = sourceScroll.verticalNormalizedPosition;
            if (resultScroll != null) resultPosition = resultScroll.verticalNormalizedPosition;
        }

        private void SwitchSource(bool showMaterial)
        {
            if (showMaterialSkills == showMaterial) return;
            RememberScroll();
            showMaterialSkills = showMaterial;
            Clear(sourceTabs);
            DrawSourceTabs();
            RenderSourceSkills();
        }

        private void DrawTransfers(RectTransform column)
        {
            var hint = Label(column, L10n.Get("FusionTransferHint"), 22, 71, 380, 58, 21, Muted);
            hint.overflowMode = TextOverflowModes.Ellipsis;
            Line(column, L10n.Get("FusionEditFrom"), 66, 137, 153, 34, 22, gold, TextAlignmentOptions.Center);
            Line(column, L10n.Get("FusionEditTo"), 231, 137, 162, 34, 22, gold, TextAlignmentOptions.Center);
            for (int i = 0; i < 6; i++)
            {
                bool stagger = i >= 3;
                if (i % 3 == 0)
                {
                    int headerY = stagger ? 459 : 184;
                    DrawStatIcon(column, stagger ? UIBookStatsIconType.Break : UIBookStatsIconType.HP,
                        29, headerY, 33);
                    Line(column, TextDataModel.GetText(stagger ? "ui_ability_break" : "ui_ability_hp"),
                        72, headerY, 317, 35, 24, Paper);
                }

                int index = i;
                int y = (stagger ? 503 : 228) + i % 3 * 71;
                bool chosen = transfer == index;
                var button = ButtonArea(column, "Transfer " + i, 17, y, 390, 65, () =>
                {
                    transfer = transfer == index ? -1 : index;
                    Clear(column);
                    DrawTransfers(column);
                });
                var frame = Skin(button.transform, LeftFrames + "[Rect]Lower/[Image]CenterFrame", 0, 0, 390, 65);
                frame.color = chosen ? gold : Muted;
                button.targetGraphic = frame;
                DrawStatIcon(button.transform, ResistanceIcons[index], 12, 15, 36);
                Line(button.transform, Rating(basis, index), 49, 0, 149, 65, 22, Paper, TextAlignmentOptions.Center);
                Line(button.transform, ">", 200, 0, 20, 65, 22, Muted, TextAlignmentOptions.Center);
                Line(button.transform, Rating(material, index), 224, 0, 151, 65, 22, chosen ? gold : Paper,
                    TextAlignmentOptions.Center);
            }
            if (transfer >= 0)
            {
                string key = (transfer < 3 ? "ui_resistance_" : "ui_resistance_break_") +
                    DamageTypes[transfer % 3].ToString().ToLowerInvariant();
                Line(column, L10n.Format("FusionEditTransferResult", TextDataModel.GetText(key), Rating(material, transfer)),
                    22, 711, 380, 35, 20, gold, TextAlignmentOptions.Center);
            }
        }

        private void DrawStatIcon(Transform parent, UIBookStatsIconType type, int x, int y, int size)
        {
            var image = Box(parent, type.ToString(), x, y, size, size).gameObject.AddComponent<Image>();
            image.sprite = UISpriteDataManager.instance.GetBookStatsIcon(type)?.icon;
            image.enabled = image.sprite != null;
            image.preserveAspect = true;
            image.color = gold;
            image.raycastTarget = false;
        }

        private static string Rating(BookModel book, int index)
        {
            var resist = CoreFusionStore.Resistance(book, index);
            var type = DamageTypes[index % 3];
            string name = index < 3 ? book.GetResistHP_Text(type, resist) : book.GetResistBP_Text(type, resist);
            string multiplier = BookModel.GetResistRate(resist).ToString("0.0##", CultureInfo.InvariantCulture);
            return L10n.Format("InspectResistance", name, multiplier);
        }

        private void DrawSourceSkills(RectTransform column, UILibrarianEquipInfoSlot template)
        {
            sourceTabs = Box(column, "Source tabs", 0, 0, 554, 132);
            DrawSourceTabs();
            sourceView = CreateSkillView(column, "Available skills", 17, 139, 522, 596, template, true);
            sourceScroll = sourceView.Scroll;
        }

        private void DrawSourceTabs()
        {
            ActionButton(sourceTabs, "FusionEditFrom", 20, 72, 250, 50, () => SwitchSource(false), true, !showMaterialSkills);
            ActionButton(sourceTabs, "FusionEditTo", 283, 72, 250, 50, () => SwitchSource(true), true, showMaterialSkills);
        }

        private void DrawResultSkills(RectTransform column, UILibrarianEquipInfoSlot template)
        {
            Portrait(column, basis, 23, 70, 100, 108);
            string defaultName = L10n.Format("FusionResultName", basis.GetName());
            var title = Line(column, string.IsNullOrWhiteSpace(fusionName) ? defaultName : fusionName,
                136, 68, 455, 43, 29, forbidden ? ForbiddenPageStyle.Red : gold);
            Line(column, L10n.Get(forbidden ? "FusionForbiddenGrade" : "FusionGrade"), 138, 111, 452, 29, 19,
                forbidden ? ForbiddenPageStyle.Red : Muted);
            Line(column, L10n.Format("FusionResultStats", CoreFusionStore.ResultHp(basis, material, forbidden),
                CoreFusionStore.ResultBreak(basis, material, forbidden)),
                138, 144, 452, 33, 22, Paper);
            Line(column, L10n.Get("UiPageName"), 24, 197, 127, 44, 23, gold);
            fusionNameInput = TextField(column, "Fusion name", L10n.Get("UiAutoNameHint"), 155, 197, 436);
            fusionNameInput.SetTextWithoutNotify(fusionName);
            fusionNameInput.onValueChanged.AddListener(value =>
            {
                fusionName = value;
                title.text = string.IsNullOrWhiteSpace(value) ? defaultName : value;
            });
            Line(column, L10n.Get("InspectInnate"), 24, 267, 185, 39, 25, gold);
            budgetLabel = Line(column, "", 211, 267, 380, 39, 23, forbidden ? ForbiddenPageStyle.Red : Paper,
                TextAlignmentOptions.MidlineRight);
            resultView = CreateSkillView(column, "Inherited skills", 19, 317, 581, 418, template, false);
            resultScroll = resultView.Scroll;
        }

        private void LateUpdate()
        {
            // A direct game-side Close (e.g. Escape) need not invoke either answer.
            if (confirming && !UIAlarmPopup.instance.IsOpened()) SetConfirmation(false);
        }

        private void SetConfirmation(bool open)
        {
            confirming = open;
            var controls = sheet.GetComponent<CanvasGroup>() ?? sheet.gameObject.AddComponent<CanvasGroup>();
            if (open) controls.Disable();
            else controls.Enable();
        }

        private void AskToFuse()
        {
            var popup = UIAlarmPopup.instance;
            if (confirming || popup.IsOpened()) return;
            SetConfirmation(true);
            popup.SetAlarmText(UIAlarmType.PassiveSuccessionChange, UIAlarmButtonType.YesNo, yes =>
            {
                if (this == null || current != this || !confirming) return;
                SetConfirmation(false);
                if (yes) Commit();
            });
            // The native alarm uses rich text. Player-assigned names must stay literal.
            string Literal(string value) => value?.Replace("<", "<noparse><</noparse>");
            string ingredients = L10n.Format(legacy == null ? "FusionConfirm" : "FusionConfirmLegacy",
                Literal(basis.GetName()), Literal(material.GetName()), Literal(legacy?.Name));
            var name = string.IsNullOrWhiteSpace(fusionName) ? L10n.Format("FusionResultName", basis.GetName()) : fusionName.Trim();
            string prompt = L10n.Format(forbidden ? "FusionConfirmForbidden" : "FusionEditConfirmName",
                Literal(name));
            ConfirmationText(popup).text = prompt + "\n" + ingredients;
        }
    }
}
