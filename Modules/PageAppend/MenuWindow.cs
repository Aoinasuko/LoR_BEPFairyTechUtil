using System;
using System.Collections.Generic;
using System.Linq;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed partial class MenuWindow
    {
        private const int PageSize = 9;
        private const UIPhase WorkbenchPhase = UIPhase.DUMMY;
        private static MenuWindow current;
        internal static bool IsOpen { get { return current != null; } }

        private UI.UIController controller;
        private RectTransform pageRoot, left, preview;
        private TextMeshProUGUI heading, nameCaption, previewTitle, displayedName, listTitle, instruction, pager, empty, notice, count;
        private TMP_InputField search, pageName;
        private RectTransform tabs, nameArea;
        private Button previousPage, nextPage, apply, back;
        private readonly Button[] tiles = new Button[PageSize];
        private readonly UIEquipDeckCardSlot[] faces = new UIEquipDeckCardSlot[PageSize];
        private readonly TextMeshProUGUI[] tileNames = new TextMeshProUGUI[PageSize];
        private readonly bool[] nativeNameMarkup = new bool[PageSize];
        private readonly TextMeshProUGUI[] quantities = new TextMeshProUGUI[PageSize];
        private readonly TextMeshProUGUI[] missingNames = new TextMeshProUGUI[PageSize];
        private readonly Image[] markers = new Image[PageSize];

        private List<PageChoice> available, matches;
        private bool browsingCreated, confirmingDelete;
        private CreatedPage selectedCreated;
        private bool selectingMaterial, changingTarget, allowForbidden;
        private DiceCardXmlInfo basis, material, completed, composed, displayed;
        private string displayedTitle, defaultName;
        private DiceEdit mode;
        private int page, baseDie, materialDie;

        internal static void Open(TMP_FontAsset font)
        {
            if (IsOpen) return;
            var ui = UI.UIController.Instance;
            ui.CallUIPhase(WorkbenchPhase);
            if (ui.CurrentUIPhase != WorkbenchPhase) return;
            var root = new GameObject("PageAppendPanel", typeof(RectTransform));
            root.transform.SetParent(ui.PanelRoot, false);
            Fill((RectTransform)root.transform);
            current = root.AddComponent<MenuWindow>();
            current.controller = ui;
            try
            {
                current.Build(font);
            }
            catch
            {
                CloseIfOpen();
                throw;
            }
        }

        internal static void CloseIfOpen()
        {
            if (!IsOpen) return;
            var screen = current;
            if (screen.controller.CurrentUIPhase == WorkbenchPhase)
                screen.controller.AbortUIPhase();
            if (current == screen && screen.controller.CurrentUIPhase != WorkbenchPhase) screen.Release();
        }

        private void LeftPhase(UIPhase phase)
        {
            if (phase != WorkbenchPhase) Release();
        }

        private void Release()
        {
            L10n.LanguageChanged -= RefreshLanguage;
            controller.PhaseEnterEvent -= LeftPhase;
            if (current == this) current = null;
            base.OnClose();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            L10n.LanguageChanged -= RefreshLanguage;
            if (controller != null) controller.PhaseEnterEvent -= LeftPhase;
            if (current == this) current = null;
            foreach (var copy in scopedFonts.Values) Destroy(copy);
        }

        private void Build(TMP_FontAsset nativeFont)
        {
            font = WithJapaneseFallback(nativeFont);
            gold = UIColorManager.Manager.GetUIColor(UIColor.Default);
            skin = UIPassiveSuccessionPopup.Instance.transform;
            // Remain below the system manual and ESC menu on the native FrontCanvas.
            var popupLayer = skin.parent;
            if (popupLayer.parent == transform.parent) transform.SetSiblingIndex(popupLayer.GetSiblingIndex());
            controller.PhaseEnterEvent += LeftPhase;
            cardTemplate = controller.GetUIPanel(UIPanelType.Page).GetComponentInChildren<UIEquipDeckCardSlot>(true);
            var black = gameObject.AddComponent<Image>();
            black.color = Color.black;
            pageRoot = Box(transform, "Page attribution", 0, 0, 1920, 1080);
            ActiveControl = pageRoot.gameObject;
            pageRoot.anchorMin = pageRoot.anchorMax = pageRoot.pivot = new Vector2(.5f, .5f);
            Resize();
            Skin(pageRoot, "[Image]Bg", 0, 0, 1920, 1080);
            Skin(pageRoot, "[Image]TotalFrame", 111, 41, 1697, 998);
            Skin(pageRoot, CentreFrame + "[Image]Bg", 870, 88, 638, 898);
            Skin(pageRoot, CentreFrame + "[Image]CenterFrame", 660, 87, 223, 895);
            Skin(pageRoot, LeftFrames + "[Mask]Image/[Image]TitleBg", 161, 93, 500, 49);
            Skin(pageRoot, "[Script]RightPanel/[Image]paternFrame/Image (1)", 1264, 93, 487, 49);
            heading = Label(pageRoot, L10n.Get("UiTitle"), 177, 91, 165, 53, 30, gold);
            FitLine(heading, 17);
            count = Label(pageRoot, "", 177, 960, 470, 39, 19, Muted, TextAlignmentOptions.Center);
            previewTitle = Label(pageRoot, "", 689, 98, 568, 55, 28, gold, TextAlignmentOptions.Center);
            listTitle = Label(pageRoot, "", 1279, 91, 455, 51, 29, gold, TextAlignmentOptions.Center);
            instruction = Label(pageRoot, "", 1276, 144, 465, 43, 19, Paper, TextAlignmentOptions.Center);
            FitLine(instruction, 15);
            notice = Label(pageRoot, "", 689, 887, 567, 68, 21, Paper, TextAlignmentOptions.Center);
            notice.enableAutoSizing = true;
            notice.fontSizeMin = 17;
            notice.fontSizeMax = 21;
            notice.overflowMode = TextOverflowModes.Ellipsis;
            nameArea = Box(pageRoot, "Name entry", 696, 815, 560, 57);
            nameCaption = Label(nameArea, L10n.Get("UiPageName"), 30, 2, 166, 46, 22, gold);
            pageName = TextField(nameArea, "PageName", L10n.Get("UiAutoNameHint"), 174, 4, 378);
            pageName.onValueChanged.AddListener(value => UpdatePreviewName());
            apply = ActionButton(pageRoot, "UiCreateAction", 694, 962, 360, 69, Commit);
            back = ActionButton(pageRoot, "UiBack", 1058, 962, 190, 69, CloseIfOpen);
            BuildInventory();
            DrawTabs();
            ChangeTarget(false);
            L10n.LanguageChanged += RefreshLanguage;
            base.OnOpen();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(UIControlManager.isControllerInput ? (At(0) != null ? tiles[0].gameObject : search.gameObject) : null);
        }

        private void RefreshLanguage()
        {
            var fonts = SingletonBehavior<LocalizedFontSetter>.Instance;
            if (fonts != null)
            {
                fonts.SetLocalizedFont(heading, ExMenuActions.MenuFontType);
                font = WithJapaneseFallback(heading.font);
                foreach (var label in pageRoot.GetComponentsInChildren<TextMeshProUGUI>(true))
                    if (label.name == "Label") label.font = font;
                pageName.fontAsset = search.fontAsset = font;
            }
            heading.text = L10n.Get("UiTitle");
            nameCaption.text = L10n.Get("UiPageName");
            ((TMP_Text)pageName.placeholder).text = L10n.Get("UiAutoNameHint");
            ((TMP_Text)search.placeholder).text = L10n.Get("UiSearchHint");
            foreach (var button in new[] { apply, back, previousPage, nextPage })
                button.GetComponentInChildren<TextMeshProUGUI>(true).text = L10n.Get(button.name);

            var cards = ItemXmlDataList.instance;
            if (basis != null) basis = cards.GetCardItem(basis.id, true);
            if (material != null) material = cards.GetCardItem(material.id, true);
            if (completed != null) completed = cards.GetCardItem(completed.id, true);
            notice.text = !browsingCreated && completed != null ? L10n.Format("UiCreatedNotice", completed.Name) : "";
            displayedTitle = null;
            // Reactivate the native slots so their localized font components also refresh.
            for (int i = 0; i < faces.Length; i++)
            {
                faces[i].gameObject.SetActive(false);
                SetCardTitleFont(tileNames[i]);
            }
            DrawTabs();
            if (browsingCreated)
                RefreshCreated(true, true);
            else
            {
                Recompose();
                ChangeTarget(selectingMaterial && basis != null, true);
            }
        }

        private void OnRectTransformDimensionsChange() { Resize(); }

        private void Resize()
        {
            if (pageRoot == null) return;
            var size = ((RectTransform)transform).rect.size;
            float scale = Mathf.Min(size.x / 1920, size.y / 1080);
            if (scale > 0) pageRoot.localScale = new Vector3(scale, scale, 1);
        }

        private void BuildInventory()
        {
            search = TextField(pageRoot, "Search", L10n.Get("UiSearchHint"), 1288, 194, 440, 70);
            search.onValueChanged.AddListener(value =>
            {
                if (!changingTarget) Filter(value);
            });
            for (int i = 0; i < PageSize; i++)
            {
                int index = i;
                var tile = ButtonArea(pageRoot, "Page " + (i + 1), 1280 + i % 3 * 147, 250 + i / 3 * 219,
                    147, 211, () => Pick(At(index)));
                tiles[i] = tile;
                var marker = Skin(tile.transform, LeftFrames + "[Rect]Lower/[Image]CenterFrame", -1, -4, 149, 215);
                markers[i] = marker;
                faces[i] = CardFace(tile.transform, 73, 90, 1.19f);
                tileNames[i] = NativeCardPreview.TitleOf(faces[i]);
                nativeNameMarkup[i] = tileNames[i].richText;
                missingNames[i] = Label(tile.transform, "", 9, 20, 129, 143, 19, Muted, TextAlignmentOptions.Center);
                missingNames[i].overflowMode = TextOverflowModes.Ellipsis;
                quantities[i] = Label(tile.transform, "", 0, 179, 147, 31, 19, Paper, TextAlignmentOptions.Center);
                tile.gameObject.AddComponent<MenuCardHover>().Preview = (entering, pointer) =>
                {
                    var candidate = At(index);
                    if (candidate != null) marker.enabled = entering || Selected(candidate);
                    if (confirmingDelete) return;
                    if (entering && candidate != null)
                        ShowDetails(L10n.Get("UiDetails"), candidate.Model?.ClassInfo);
                    else if (!entering && !MovingToScrollablePreview(pointer))
                        DefaultPreview();
                };
            }
            previousPage = ActionButton(pageRoot, "UiPreviousPage", 1281, 916, 104, 48, () => Turn(-1));
            nextPage = ActionButton(pageRoot, "UiNextPage", 1638, 916, 104, 48, () => Turn(1));
            pager = Label(pageRoot, "", 1385, 916, 253, 48, 20, Muted, TextAlignmentOptions.Center);
            empty = Label(pageRoot, "", 1293, 473, 438, 136, 23, Muted, TextAlignmentOptions.Center);
        }

        private bool MovingToScrollablePreview(PointerEventData pointer)
        {
            if (pointer == null || preview == null || (browsingCreated ? selectedCreated != null : composed != null || completed != null))
                return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(preview, pointer.position,
                pointer.enterEventCamera, out var local)) return false;
            // The first inventory column starts just beyond the preview. Keep an unselected
            // candidate visible while the pointer crosses this gap to read its remaining effects.
            var area = preview.rect;
            area.xMax += 24f;
            return area.Contains(local) && preview.GetComponentInChildren<ScrollRect>() != null;
        }

        private void ChangeTarget(bool donor, bool preserveList = false)
        {
            if (donor && basis == null) return;
            selectingMaterial = donor;
            if (!preserveList)
            {
                changingTarget = true;
                search.text = "";
                changingTarget = false;
            }
            available = CompositionStore.GetAvailable()
                .Where(card => !donor || CompositionStore.IsMaterial(basis, card.ClassInfo, allowForbidden))
                .OrderBy(card => card.GetSpec().Cost).ThenBy(card => card.GetName())
                .Select(card => new PageChoice(card)).ToList();
            listTitle.text = donor ? L10n.Get("UiMaterialList") : L10n.Get("UiBaseList");
            if (!donor) instruction.text = L10n.Get("UiBaseListHint");
            else if (allowForbidden) instruction.text = L10n.Get("UiMaterialListHintUnlocked");
            else instruction.text = L10n.Format("UiMaterialListHint", basis.Spec.Cost);
            Filter(search.text, preserveList ? page : 0);
            DrawSelection();
            DefaultPreview();
        }

        private void Filter(string value, int targetPage = 0, bool keepSelection = false)
        {
            page = targetPage;
            matches = available.Where(c => c.Name.IndexOf(value, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            if (!keepSelection && browsingCreated && selectedCreated != null && (confirmingDelete || !matches.Any(c => c.Created.Slot == selectedCreated.Slot)))
            {
                selectedCreated = null;
                confirmingDelete = false;
                DrawCreatedSelection();
            }
            DrawList();
            DefaultPreview();
        }

        private void Turn(int delta)
        {
            if (confirmingDelete) CancelDelete();
            page += delta;
            DrawList();
            DefaultPreview();
        }

        private PageChoice At(int index)
        {
            int n = page * PageSize + index;
            return matches != null && n >= 0 && n < matches.Count ? matches[n] : null;
        }

        private void DrawList()
        {
            int pages = Math.Max(1, (matches.Count + PageSize - 1) / PageSize);
            page = Mathf.Clamp(page, 0, pages - 1);
            for (int i = 0; i < PageSize; i++)
            {
                var candidate = At(i);
                tiles[i].gameObject.SetActive(candidate != null);
                if (candidate == null) continue;
                if (candidate.Model != null)
                {
                    tileNames[i].richText = !browsingCreated && nativeNameMarkup[i];
                    faces[i].SetData(candidate.Model);
                    faces[i].SetGrayScaleArtwork(false);
                }
                faces[i].gameObject.SetActive(candidate.Model != null);
                missingNames[i].text = candidate.Model == null ? candidate.Name : "";
                quantities[i].text = L10n.Format("UiStock", browsingCreated ? candidate.Created.Stock : candidate.Model.num);
                markers[i].enabled = Selected(candidate);
            }
            SetButtonEnabled(previousPage, page > 0);
            SetButtonEnabled(nextPage, page + 1 < pages);
            pager.text = (page + 1) + " / " + pages;
            empty.text = matches.Count > 0 ? "" : available.Count > 0 ? L10n.Get("UiNoSearchResults") :
                browsingCreated ? (CompositionPersistence.StorageWarning == null ? L10n.Get("UiNoCreatedPages") : L10n.Get("UiCreatedDataUnavailable")) :
                selectingMaterial ? L10n.Get("UiNoMaterialPages") : L10n.Get("UiNoBasePages");
        }

        private bool Selected(PageChoice choice)
        {
            if (browsingCreated) return selectedCreated != null && choice.Created?.Slot == selectedCreated.Slot;
            return choice.Model != null && choice.Model.ClassInfo == (selectingMaterial ? material : basis);
        }

        private void Pick(PageChoice choice)
        {
            if (choice == null) return;
            if (browsingCreated)
            {
                confirmingDelete = false;
                selectedCreated = choice.Created;
                notice.text = "";
                DrawList();
                DrawCreatedSelection();
                DefaultPreview();
                return;
            }
            var picked = choice.Model;
            completed = null;
            notice.text = "";
            if (selectingMaterial)
                material = picked.ClassInfo;
            else
            {
                basis = picked.ClassInfo;
                if (material != null && !CompositionStore.IsMaterial(basis, material, allowForbidden))
                {
                    material = null;
                    pageName.SetTextWithoutNotify("");
                }
            }
            mode = DiceEdit.None;
            baseDie = materialDie = 0;
            Recompose();
            if (!selectingMaterial)
                ChangeTarget(true);
            else
            {
                DrawList();
                DrawSelection();
                DefaultPreview();
            }
        }

        private void DrawSelection()
        {
            Retire(left);
            left = Box(pageRoot, "Selected pages", 163, 148, 505, 817);
            SourceSlot(false, basis, 0);
            SourceSlot(true, material, 195);
            Section(left, 0, 390, 505, 351);
            Label(left, L10n.Get("UiEditDice"), 20, 397, 465, 40, 26, gold);
            bool both = basis != null && material != null;
            bool dice = both && basis.DiceBehaviourList.Count > 0 && material.DiceBehaviourList.Count > 0;
            ModeButton("UiKeepDice", 15, DiceEdit.None, both);
            ModeButton("UiReplaceDie", 169, DiceEdit.Replace, dice);
            ModeButton("UiAddDieEffect", 336, DiceEdit.Append, dice && material.DiceBehaviourList.Any(d => !string.IsNullOrEmpty(d.Script)));
            if (mode == DiceEdit.None || !dice)
            {
                Label(left, both ? L10n.Get("UiKeepDiceHint") :
                    L10n.Get("UiSelectPairHint"), 28, 506, 451, 127, 23, Paper);
            }
            else
            {
                DrawDie(false, 504);
                DrawDie(true, 618);
            }
            ForbiddenToggle(left, "Forbidden Combat Page", 4, 748, 495, allowForbidden, ToggleForbidden);
            RefreshCapacity();
            SetButtonEnabled(apply, both && CompositionStore.Count < CompositionStore.Limit && CompositionPersistence.StorageWarning == null);
            if (CompositionPersistence.StorageWarning != null) notice.text = CompositionPersistence.StorageWarning;
            else if (CompositionPersistence.MigrationWarning != null) notice.text = CompositionPersistence.MigrationWarning;
            else if (CompositionStore.Count >= CompositionStore.Limit) notice.text = L10n.Format("UiAtCapacity", CompositionStore.Limit);
            else if (both && string.IsNullOrEmpty(notice.text)) notice.text = L10n.Get("UiConsumePair");
        }

        private void ToggleForbidden()
        {
            allowForbidden = !allowForbidden;
            completed = null;
            notice.text = "";
            bool removeMaterial = material != null && !CompositionStore.IsMaterial(basis, material, allowForbidden);
            if (removeMaterial)
            {
                material = null;
                baseDie = materialDie = 0;
                mode = DiceEdit.None;
                pageName.SetTextWithoutNotify("");
                notice.text = L10n.Get("UiMaterialDeselected");
            }
            Recompose();
            ChangeTarget(removeMaterial || selectingMaterial, !removeMaterial);
        }

        private void SourceSlot(bool donor, DiceCardXmlInfo card, float y)
        {
            bool active = selectingMaterial == donor;
            var slot = ButtonArea(left, donor ? "MaterialSelection" : "BaseSelection", 0, y, 505, 191, () => ChangeTarget(donor));
            slot.interactable = !donor || basis != null;
            Section(slot.transform, 0, 0, 505, 191);
            Skin(slot.transform, LeftFrames + "[Image]OnlyBookBg", 13, 14, 480, 163);
            var title = donor ? L10n.Get("UiMaterialPage") : L10n.Get("UiBasePage");
            Label(slot.transform, title, 20, 4, 293, 41, 25, gold);
            Label(slot.transform, active ? L10n.Get("UiSelecting") : (card != null ? L10n.Get("UiChangeSelection") : ""), 315, 4, 164, 41, 19,
                active ? Color.white : gold, TextAlignmentOptions.Right);
            if (card == null)
                Label(slot.transform, donor && basis == null ? L10n.Get("UiBaseFirst") : L10n.Get("UiChooseFromList"), 20, 51, 464, 105, 24, Muted, TextAlignmentOptions.Center);
            else
            {
                CardFace(slot.transform, 93, 111, .82f).SetData(new DiceCardItemModel(card));
                var name = Label(slot.transform, card.Name, 174, 47, 304, 76, 28, Paper);
                name.enableAutoSizing = true;
                name.fontSizeMin = 19;
                name.fontSizeMax = 28;
                Label(slot.transform, L10n.Format("UiCost", card.Spec.Cost), 176, 124, 280, 42, 22, gold);
            }
        }

        private void ModeButton(string captionKey, float x, DiceEdit edit, bool enabled)
        {
            ActionButton(left, captionKey, x, 443, edit == DiceEdit.Replace ? 163 : 153, 49, () =>
            {
                mode = edit;
                if (edit == DiceEdit.Append && string.IsNullOrEmpty(material.DiceBehaviourList[materialDie].Script))
                    materialDie = material.DiceBehaviourList.FindIndex(d => !string.IsNullOrEmpty(d.Script));
                Recompose();
                DrawSelection();
                DefaultPreview();
            }, enabled, mode == edit);
        }

        private void DrawDie(bool donor, float y)
        {
            var info = donor ? material : basis;
            var dice = info.DiceBehaviourList;
            int index = donor ? materialDie : baseDie;
            var allowed = Enumerable.Range(0, dice.Count)
                .Where(i => !donor || mode != DiceEdit.Append || !string.IsNullOrEmpty(dice[i].Script)).ToList();
            Action<int> move = delta =>
            {
                int chosen = allowed[(allowed.IndexOf(index) + delta + allowed.Count) % allowed.Count];
                if (donor) materialDie = chosen; else baseDie = chosen;
                Recompose();
                DrawSelection();
                DefaultPreview();
            };
            Label(left, donor ? L10n.Get("UiMaterial") : L10n.Get("UiBase"), 17, y, 96, 43, 22, gold);
            ActionButton(left, "UiPreviousDie", 112, y, 63, 43, () => move(-1), allowed.Count > 1);
            FitLine(Label(left, (index + 1) + "  " + DieName(dice[index]), 179, y, 233, 43, 22, Paper, TextAlignmentOptions.Center), 16);
            ActionButton(left, "UiNextDie", 420, y, 63, 43, () => move(1), allowed.Count > 1);
            string desc = Singleton<BattleCardAbilityDescXmlList>.Instance.GetAbilityDesc(dice[index]);
            if (string.IsNullOrEmpty(desc)) desc = Singleton<BattleCardDescXmlList>.Instance.GetBehaviourDesc(info.id, index);
            var summary = Label(left, string.IsNullOrEmpty(desc) ? L10n.Get("UiNoDieEffect") : desc, 19, y + 44, 457, 62, 19, Muted);
            summary.overflowMode = TextOverflowModes.Ellipsis;
        }

        private void Recompose()
        {
            composed = null;
            defaultName = null;
            if (previewError != null && notice.text == previewError) notice.text = "";
            previewError = null;
            if (basis == null || material == null) return;
            using (var attempt = CreationDiagnostic.Begin("preview", basis, material, mode, baseDie, materialDie))
            {
                try
                {
                    int id = CompositionStore.FindNextId(attempt);
                    if (id == 0) return;
                    attempt.Detail("resultId", id);
                    composed = Effects.Compose(basis, material, new LorId(Entry.PackageId, id),
                        mode == DiceEdit.None ? -1 : baseDie, mode == DiceEdit.None ? -1 : materialDie, mode == DiceEdit.Append);
                    attempt.Stage("preview.title");
                    defaultName = composed.workshopName;
                    UpdatePreviewName();
                }
                catch (Exception ex)
                {
                    composed = null;
                    defaultName = null;
                    var reason = L10n.Get("UiPreviewFailed");
                    attempt.Report(reason, ex);
                    notice.text = previewError = FailureNotice(reason);
                }
            }
        }

        private string previewError;

        private static string FailureNotice(string reason) => CreationDiagnostic.LastReportId == 0 ? reason :
            L10n.Format("UiCreationLog", CreationDiagnostic.LastReportId, reason);

        private void UpdatePreviewName()
        {
            if (composed == null) return;
            string value = pageName.text.Trim();
            composed.workshopName = value.Length == 0 ? defaultName : value;
            if (displayed == composed && displayedName != null) displayedName.text = composed.workshopName;
        }

        private void Commit()
        {
            if (browsingCreated || !apply.interactable || !string.IsNullOrEmpty(Input.compositionString)) return;
            string error;
            if (!CompositionStore.TryCreateNamed(basis, material, mode, baseDie, materialDie, pageName.text, out completed, out error, allowForbidden))
            {
                notice.text = FailureNotice(error);
                return;
            }
            notice.text = L10n.Format("UiCreatedNotice", completed.Name);
            basis = material = composed = null;
            allowForbidden = false;
            pageName.text = "";
            mode = DiceEdit.None;
            baseDie = materialDie = 0;
            ChangeTarget(false);
        }

        private void DefaultPreview()
        {
            if (browsingCreated) ShowDetails(selectedCreated != null ? L10n.Get("UiCreatedDetail") : L10n.Get("UiDetails"),
                selectedCreated == null ? At(0)?.Model?.ClassInfo : selectedCreated.Card);
            else if (completed != null) ShowDetails(L10n.Get("UiCompletedDetail"), completed);
            else if (composed != null) ShowDetails(L10n.Get("UiResultPreview"), composed);
            else if (basis != null) ShowDetails(L10n.Get("UiBasePage"), basis);
            else ShowDetails(L10n.Get("UiDetails"), At(0)?.Model?.ClassInfo);
        }

        private void ShowDetails(string title, DiceCardXmlInfo card)
        {
            if (preview != null && displayed == card && displayedTitle == title) return;
            Retire(preview);
            displayed = card;
            displayedTitle = title;
            bool forbidden = CompositionStore.IsForbidden(card);
            previewTitle.text = forbidden ? L10n.Format("ForbiddenPageHeading", title) : title;
            previewTitle.color = forbidden ? ForbiddenPageStyle.Red : gold;
            preview = Box(pageRoot, "Native card details", 694, 157, 568, browsingCreated ? 728 : 644);
            displayedName = NativeCardPreview.Show(preview, card, font, isDraft: card != null && card == composed);
            SetCardTitleFont(displayedName);
        }

        private static readonly string[] DieKeys = { "UiSlash", "UiPierce", "UiBlunt", "UiBlock", "UiEvade", "UiNone" };

        private static string DieName(DiceBehaviour die)
        {
            int detail = (int)die.Detail;
            string kind = detail >= 0 && detail < DieKeys.Length ? L10n.Get(DieKeys[detail]) : die.Detail.ToString();
            return L10n.Format(die.Type == BehaviourType.Standby ? "UiCounterDieRange" : "UiDieRange",
                kind, die.GetMinText(), die.GetMaxText());
        }
    }
}


