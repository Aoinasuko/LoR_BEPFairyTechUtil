using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPSaveBattleFormation
{
    internal sealed partial class FormationMenu : MonoBehaviour
    {
        private const int PageSize = 5;
        private const int SlotCount = FormationStore.Capacity;
        private const float PortraitRowCenterX = 1162f;
        private static FormationMenu current;
        internal static bool IsOpen => current != null;

        private UI.UIController controller;
        private RectTransform screen, content;
        private Transform skin;
        private SephirahType floor;
        private int page;
        private string language;
        private TextMeshProUGUI floorTitle, pageCounter;
        private Button previous, next;
        private readonly Button[] saveButtons = new Button[PageSize];
        private readonly Button[] loadButtons = new Button[PageSize];
        private readonly TextMeshProUGUI[] numbers = new TextMeshProUGUI[PageSize];
        private readonly TMP_InputField[] names = new TMP_InputField[PageSize];
        private readonly Dictionary<int, string> draftNames = new Dictionary<int, string>();
        private readonly TextMeshProUGUI[] details = new TextMeshProUGUI[PageSize];
        private readonly Dictionary<SephirahType, CanvasGroup> floors = new Dictionary<SephirahType, CanvasGroup>();
        private readonly UICharacterSlot[] portraits = new UICharacterSlot[5];
        private int nameEditEndedFrame = -1;

        internal static void Open()
        {
            var ui = UI.UIController.Instance;
            if (IsOpen || !ui || ui.CurrentUIPhase != UIPhase.Sephirah) return;
            var initialFloor = ui.CurrentSephirah;
            ui.CallUIPhase(UIPhase.DUMMY);
            if (ui.CurrentUIPhase != UIPhase.DUMMY) return;
            var root = new GameObject("BEP Battle Formations", typeof(RectTransform));
            root.transform.SetParent(ui.PanelRoot, false);
            root.AddComponent<Image>().color = Color.black;
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            current = root.AddComponent<FormationMenu>();
            current.controller = ui;
            current.floor = initialFloor;
            ui.PhaseEnterEvent += current.OnPhaseChanged;
            try
            {
                current.Build();
            }
            catch
            {
                current.Close();
                throw;
            }
        }

        private void Build()
        {
            language = TextDataModel.CurrentLanguage;
            skin = UIPassiveSuccessionPopup.Instance.transform;
            var popupLayer = skin.parent;
            if (popupLayer.parent == transform.parent) transform.SetSiblingIndex(popupLayer.GetSiblingIndex());
            screen = Box(transform, "Screen", 0, 0, 1920, 1080);
            screen.pivot = screen.anchorMin = screen.anchorMax = new Vector2(.5f, .5f);
            Resize();
            Skin(screen, "[Image]Bg", 0, 0, 1920, 1080);
            Skin(screen, "[Image]TotalFrame", 12, 0, 1896, 1080);
            content = Box(screen, "Menu", 0, 0, 1920, 1080);
            Label(content, L10n.Get("Title"), 107, 59, 407, 62, 40, Gold, TextAlignmentOptions.Center);
            const float floorTitleWidth = 840f;
            floorTitle = Label(content, "", PortraitRowCenterX - floorTitleWidth / 2, 58, floorTitleWidth, 58,
                35, Gold, TextAlignmentOptions.Center);
            ActionButton(content, L10n.Get("Back"), 1597, 65, 183, 46, Close);

            BuildFloors();
            BuildPortraits();
            previous = ActionButton(content, L10n.Get("Previous"), 1014, 373, 232, 44, () => ChangePage(-1));
            for (int i = 0; i < PageSize; i++)
            {
                int rowIndex = i;
                var row = Box(content, "Slot " + i, 544, 426 + i * 87, 1236, 80);
                Section(row, 0, 0, 1236, 80);
                numbers[i] = Label(row, "", 22, 8, 91, 63, 31, Gold, TextAlignmentOptions.Center);
                names[i] = CreateNameField(row);
                names[i].onValueChanged.AddListener(value => draftNames[page * PageSize + rowIndex] = value);
                names[i].onEndEdit.AddListener(_ => nameEditEndedFrame = Time.frameCount);
                details[i] = Label(row, "", 134, 46, 668, 27, 20, Muted);
                saveButtons[i] = ActionButton(row, L10n.Get("Save"), 817, 15, 168, 48, () => SaveRow(rowIndex));
                loadButtons[i] = ActionButton(row, L10n.Get("Load"), 1000, 15, 209, 48, () =>
                {
                    FormationController.Load(page * PageSize + rowIndex, floor);
                    ShowFloor(true);
                });
            }
            next = ActionButton(content, L10n.Get("Next"), 1014, 867, 232, 44, () => ChangePage(1));
            pageCounter = Label(content, "", 1593, 869, 168, 43, 22, Muted, TextAlignmentOptions.Right);
            ActionButton(content, L10n.Get("ClearFloor"), 689, 946, 449, 59, () => AskToClear(false));
            ActionButton(content, L10n.Get("ClearAll"), 1162, 946, 449, 59, () => AskToClear(true));
            DrawSlots();
            ShowFloor(false);
            if (EventSystem.current && !EventSystem.current.alreadySelecting)
                EventSystem.current.SetSelectedGameObject(saveButtons[0].gameObject);
        }

        private static string FloorName(SephirahType type) =>
            TextDataModel.GetText("ui_" + type.ToString().ToLowerInvariant() + "floor");

        private void ChangePage(int delta)
        {
            int target = Mathf.Clamp(page + delta, 0, (SlotCount - 1) / PageSize);
            if (target == page) return;
            foreach (var input in names)
                if (input.isFocused) input.DeactivateInputField();
            page = target;
            DrawSlots();
        }

        private void DrawSlots()
        {
            for (int i = 0; i < PageSize; i++)
            {
                int index = page * PageSize + i;
                var preset = FormationController.GetSlot(index);
                numbers[i].text = (index + 1).ToString("D2");
                string value = draftNames.TryGetValue(index, out var draft) ? draft : preset?.Name;
                names[i].SetTextWithoutNotify(value ?? string.Empty);
                var readable = preset != null && preset.Members.Count > 0;
                details[i].text = readable ? L10n.Format("SlotDetails", FloorName(preset.Floor), preset.Members.Count)
                    : (preset == null ? L10n.Get("Empty") : "");
                SetEnabled(loadButtons[i], readable);
            }
            SetEnabled(previous, page > 0);
            SetEnabled(next, (page + 1) * PageSize < SlotCount);
            pageCounter.text = (page + 1) + " / " + ((SlotCount - 1) / PageSize + 1);
        }

        private void AskToClear(bool all)
        {
            var target = floor;
            var message = all ? L10n.Get("ConfirmAll") : L10n.Format("ConfirmFloor", FloorName(target));
            Feedback.Confirm(message, () =>
            {
                if (!this || current != this) return;
                FormationController.Clear(target, all);
                ShowFloor(true);
            });
        }

        private void SaveRow(int row)
        {
            if (!string.IsNullOrEmpty(Input.compositionString)) return;
            int index = page * PageSize + row;
            var target = floor;
            var saved = FormationController.GetSlot(index);
            string name = names[row].text.Trim();
            if (name.Length == 0) name = saved?.Name ?? L10n.Format("DefaultName", FloorName(target));

            void Commit()
            {
                if (!this || current != this || !FormationController.Save(index, target, name)) return;
                draftNames.Remove(index);
                DrawSlots();
            }
            if (saved == null) Commit();
            else Feedback.Confirm(L10n.Format("OverwritePrompt", index + 1), Commit);
        }

        private bool EditingName()
        {
            foreach (var input in names)
                if (input && input.isFocused) return true;
            return false;
        }

        private void Update()
        {
            if (NativeDialogOpen() || EditingName()) return;
            if (language != TextDataModel.CurrentLanguage)
            {
                // Localization Manager can switch languages through the native options menu.
                screen.gameObject.SetActive(false);
                Destroy(screen.gameObject);
                floors.Clear();
                Build();
            }
            if (Input.GetKeyDown(KeyCode.PageUp)) ChangePage(-1);
            else if (Input.GetKeyDown(KeyCode.PageDown)) ChangePage(1);
        }

        private static bool NativeDialogOpen() =>
            UIAlarmPopup.instance && UIAlarmPopup.instance.IsOpened() ||
            UI.UIController.Instance.AllCheckOpen() ||
            SingletonBehavior<UIPopupWindowManager>.Instance.AllCheckOpen();

        internal static bool HandleEscape()
        {
            if (!IsOpen || SingletonBehavior<UIPopupWindowManager>.Instance.AllCheckOpen()) return true;
            if (UIAlarmPopup.instance && UIAlarmPopup.instance.IsOpened())
            {
                UIAlarmPopup.instance.OnNoButton();
                return false;
            }
            if (UI.UIController.Instance.AllCheckOpen()) return true;
            // Let TMP consume Escape during editing, regardless of whether its input
            // update runs before or after the native ESC handler this frame.
            if (!current.EditingName() && current.nameEditEndedFrame != Time.frameCount) current.Close();
            return false;
        }

        private void Close()
        {
            if (controller.CurrentUIPhase == UIPhase.DUMMY) controller.AbortUIPhase();
        }

        private void OnPhaseChanged(UIPhase phase)
        {
            if (phase == UIPhase.DUMMY) return;
            controller.PhaseEnterEvent -= OnPhaseChanged;
            current = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (controller) controller.PhaseEnterEvent -= OnPhaseChanged;
            if (current == this) current = null;
            if (bilingualFont) Destroy(bilingualFont);
        }

        private void OnRectTransformDimensionsChange() { Resize(); }

        private void Resize()
        {
            if (!screen) return;
            var size = ((RectTransform)transform).rect.size;
            float scale = Mathf.Min(size.x / 1920, size.y / 1080);
            if (scale > 0) screen.localScale = new Vector3(scale, scale, 1);
        }
    }

    [HarmonyPatch(typeof(UIPopupWindowManager), nameof(UIPopupWindowManager.OnESC))]
    internal static class FormationEscapePatch
    {
        private static bool Prefix() => FormationMenu.HandleEscape();
    }
}
