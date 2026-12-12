using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.SimulationBattle
{
    internal sealed class FloorPicker : MonoBehaviour
    {
        private readonly List<FloorButton> rows = new List<FloorButton>();
        private GameObject original;
        private bool originalVisible;
        private TextMeshProUGUI font;
        private Image frame, highlight;
        private int lastSelection;
        private FloorButton back;
        private SephirahType exportFloor;
        private FormationShare.ExportData export;
        private readonly HashSet<string> extras = new HashSet<string>(StringComparer.Ordinal);
        private int page;
        private const int PageSize = 5;
        private bool Japanese => TextDataModel.CurrentLanguage == "jp";

        internal static void Open()
        {
            var popups = SingletonBehavior<UIPopupWindowManager>.Instance;
            if (popups == null || popups.AllCheckOpen()) return;
            var panel = (UIEscPanel)popups.popupPanels[(int)UIPopupType.Esc];
            popups.OpenUI(UIPopupType.Esc);
            try
            {
                var root = Box(panel.transform, "FloorSparring", 0, 0, 0, 0);
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.gameObject.AddComponent<Image>().color = Color.clear;
                root.gameObject.AddComponent<FloorPicker>().Build(panel);
            }
            catch
            {
                Close();
                throw;
            }
        }

        private static void Close() => SingletonBehavior<UIPopupWindowManager>.Instance.CloseUI(UIPopupType.Esc);

        private void OnDisable()
        {
            if (original) original.SetActive(originalVisible);
            if (gameObject.activeSelf) gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Build(UIEscPanel panel)
        {
            var template = panel.buttons[0];
            font = template.GetComponentInChildren<TextMeshProUGUI>(true);
            frame = template.transform.Find("[Image]Bg").GetComponent<Image>();
            highlight = template.transform.Find("[Image]TitleFrame").GetComponent<Image>();
            original = template.transform.parent.gameObject;
            originalVisible = original.activeSelf;
            original.SetActive(false);

            DrawFloors(false);
        }

        private void ClearControls()
        {
            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            rows.Clear();
        }

        private void DrawFloors(bool exporting)
        {
            ClearControls();
            export = null;
            extras.Clear();
            Label(transform, exporting ? T("編成のエクスポート", "Export formation") : T("模擬戦", "Floor Sparring"), 0, 262, 920, 68, 49);
            Label(transform, exporting ? T("共有する階を選択", "Choose a floor to share") : T("対戦する相手の階を選択", "Choose the opposing floor"), 0, 199, 900, 50, 31);
            var floors = LibraryModel.Instance.GetOpenedFloorList().Select(x => x.Sephirah)
                .Distinct().Select(floor => new { Floor = floor, Count = Reception.GetRoster(floor).Count })
                .Where(x => x.Count > 0).ToList();
            for (int i = 0; i < floors.Count; i++)
            {
                var entry = floors[i];
                var floor = entry.Floor;
                float x = floors.Count == 1 ? 0 : (i % 2 == 0 ? -217 : 217);
                var key = "ui_" + floor.ToString().ToLowerInvariant() + "floor";
                var button = Choice("Floor-" + floor, x, 124 - 72 * (i / 2), 418, () =>
                {
                    if (exporting) ChooseRequirements(floor);
                    else Launch(floor);
                });
                var emblem = Box(button.transform, "Emblem", -147, 0, 52, 52).gameObject.AddComponent<Image>();
                emblem.sprite = UISpriteDataManager.instance._floorIconSet[(int)floor].icon;
                emblem.preserveAspect = true;
                emblem.raycastTarget = false;
                Label(button.transform, TextDataModel.GetText(key), 7, 0, 225, 52, 33);
                Label(button.transform, Japanese ? entry.Count + "人" : "×" + entry.Count, 150, 0, 54, 50, 24);
                rows.Add(button);
            }
            if (rows.Count == 0)
                Label(transform, T("出撃できる司書がいません", "No librarians are available."), 0, 0, 780, 56, 32);
            back = Footer("Back", T("戻る", "Back"), 0, () =>
            {
                if (exporting) DrawFloors(false);
                else Close();
            });
            var actions = new List<FloorButton>();
            if (!exporting) actions.Add(Footer("Export", T("エクスポート", "Export"), -290, () => DrawFloors(true)));
            actions.Add(back);
            if (!exporting) actions.Add(Footer("Import", T("インポート", "Import"), 290, Import));
            for (int i = 0; i < rows.Count; i++)
            {
                var other = i % 2 == 0 ? i + 1 : i - 1;
                var side = other < rows.Count ? rows[other] : rows[i];
                var bottom = exporting ? back : actions[i % 2 == 0 ? 0 : 2];
                rows[i].navigation = NavigationFor(i < 2 ? bottom : rows[i - 2],
                    i + 2 >= rows.Count ? bottom : rows[i + 2], side, side);
            }
            WireFooter(actions);
            Focus(rows.FirstOrDefault() ?? back);
        }

        private void ChooseRequirements(SephirahType floor)
        {
            try
            {
                export = FormationShare.Capture(floor);
                exportFloor = floor;
                extras.Clear();
                page = 0;
                DrawRequirements();
            }
            catch (Exception e) { Error(T("編成を読み取れませんでした。", "Could not read the formation."), e); }
        }

        private void DrawRequirements()
        {
            ClearControls();
            var packages = export.Active.OrderByDescending(p => export.Required.Contains(p.Key))
                .ThenBy(p => p.Value, StringComparer.CurrentCulture).ThenBy(p => p.Key, StringComparer.Ordinal).ToList();
            int pages = Math.Max(1, (packages.Count + PageSize - 1) / PageSize);
            Label(transform, T("必要MOD", "Required mods") + "    " + (page + 1) + " / " + pages, 0, 265, 900, 63, 46);
            Label(transform, T("必要な機能　", "Required features  ") + string.Join(", ", export.RequiredFeatures),
                0, 204, 920, 43, 27);
            int index = 0;
            foreach (var item in packages.Skip(page * PageSize).Take(PageSize))
            {
                string id = item.Key;
                bool required = export.Required.Contains(id);
                TextMeshProUGUI mark = null;
                var button = Choice("Mod-" + id, 0, 137 - 72 * index++, 830, () =>
                {
                    if (required) return;
                    if (!extras.Remove(id)) extras.Add(id);
                    mark.text = extras.Contains(id) ? T("追加", "Added") : "＋";
                });
                Label(button.transform, item.Value, -55, 12, 625, 36, 29);
                Label(button.transform, id, -55, -17, 625, 24, 19);
                mark = Label(button.transform, required ? T("自動", "Auto") : extras.Contains(id) ? T("追加", "Added") : "＋",
                    320, 0, 100, 47, 26);
                button.interactable = !required;
                if (!required) rows.Add(button);
            }
            var actions = new List<FloorButton>();
            if (page > 0) actions.Add(Footer("Previous", T("前へ", "Previous"), -365, () => { page--; DrawRequirements(); }, 165));
            back = Footer("Back", T("戻る", "Back"), -122, () => DrawFloors(true), 215);
            var save = Footer("Save", T("保存先を選ぶ", "Save as…"), 122, Save, 245);
            actions.Add(back);
            actions.Add(save);
            if (page + 1 < pages) actions.Add(Footer("Next", T("次へ", "Next"), 365, () => { page++; DrawRequirements(); }, 165));
            for (int i = 0; i < rows.Count; i++)
                rows[i].navigation = NavigationFor(i == 0 ? back : rows[i - 1],
                    i + 1 == rows.Count ? save : rows[i + 1], actions.First(), actions.Last());
            WireFooter(actions);
            Focus(save);
        }

        private void Save()
        {
            try
            {
                var path = FormationFileDialog.Choose(true, exportFloor);
                if (path == null) return;
                FormationShare.Save(export, path, extras);
                DrawFloors(false);
                UIAlarmPopup.instance.SetAlarmText(T("編成を保存し、【必要MOD】をクリップボードにコピーしました。", "Formation saved. The required mod list was copied to the clipboard.")
                    + Environment.NewLine + path);
            }
            catch (Exception e) { Error(T("エクスポートでエラーが発生しました。", "Could not complete the export."), e); }
        }

        private void Import()
        {
            try
            {
                var path = FormationFileDialog.Choose(false);
                if (path == null) return;
                Close();
                FormationShare.Import(path);
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Invite);
            }
            catch (Exception e) { Error(T("編成をインポートできませんでした。", "Could not import the formation."), e); }
        }

        private static void Error(string message, Exception e)
        {
            Debug.LogWarning("[BEPFTU.SimulationBattle] " + message + " " + e);
            UIAlarmPopup.instance.SetAlarmText(message + Environment.NewLine + e.GetBaseException().Message);
        }

        private string T(string jp, string en) => Japanese ? jp : en;

        private FloorButton Footer(string name, string title, float x, Action action, float width = 265)
        {
            var button = Choice(name, x, -255, width, action);
            Label(button.transform, title, 0, 0, width - 16, 54, 32);
            return button;
        }

        private void WireFooter(List<FloorButton> actions)
        {
            for (int i = 0; i < actions.Count; i++)
                actions[i].navigation = NavigationFor(rows.LastOrDefault() ?? actions[i], rows.FirstOrDefault() ?? actions[i],
                    actions[(i + actions.Count - 1) % actions.Count], actions[(i + 1) % actions.Count]);
        }

        private void Focus(FloorButton button)
        {
            if (EventSystem.current != null && !EventSystem.current.alreadySelecting) button.Select();
            lastSelection = Time.frameCount;
        }

        private static Navigation NavigationFor(Selectable up, Selectable down, Selectable left, Selectable right)
        {
            return new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down,
                selectOnLeft = left, selectOnRight = right };
        }

        private void Launch(SephirahType floor)
        {
            Close();
            try
            {
                Reception.Start(floor);
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Invite);
            }
            catch (Exception e)
            {
                Debug.LogError("[BEPFTU.SimulationBattle] " + e);
                UIAlarmPopup.instance.SetAlarmText((Japanese ? "模擬戦を開始できませんでした。 " : "Could not start sparring. ") + e.Message);
            }
        }

        private FloorButton Choice(string name, float x, float y, float width, Action action)
        {
            var rect = Box(transform, name, x, y, width, 65);
            var image = rect.gameObject.AddComponent<Image>();
            ApplyFrame(frame, image);
            var glow = Box(rect, "Focus", 0, 0, width, 65).gameObject.AddComponent<Image>();
            ApplyFrame(highlight, glow);
            glow.raycastTarget = false;
            glow.gameObject.SetActive(false);
            var button = rect.gameObject.AddComponent<FloorButton>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = image;
            button.OnFocus = selected =>
            {
                if (selected) lastSelection = Time.frameCount;
                glow.gameObject.SetActive(selected);
            };
            button.onClick.AddListener(() =>
            {
                if (!isActiveAndEnabled || !button.isActiveAndEnabled || !button.IsInteractable() || UIAlarmPopup.instance.IsOpened()) return;
                lastSelection = Time.frameCount;
                action();
            });
            return button;
        }

        private void LateUpdate()
        {
            if (!EventSystem.current || UIAlarmPopup.instance.IsOpened()) return;
            var selection = EventSystem.current.currentSelectedGameObject;
            if (!selection || !selection.transform.IsChildOf(transform))
            {
                if (!EventSystem.current.alreadySelecting) (rows.FirstOrDefault() ?? back).Select();
                return;
            }
            var row = selection.GetComponent<FloorButton>();
            if (row == null || lastSelection == Time.frameCount) return;
            var nav = row.navigation;
            if (Input.GetKeyDown(KeyCode.UpArrow)) nav.selectOnUp?.Select();
            else if (Input.GetKeyDown(KeyCode.DownArrow)) nav.selectOnDown?.Select();
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) nav.selectOnLeft?.Select();
            else if (Input.GetKeyDown(KeyCode.RightArrow)) nav.selectOnRight?.Select();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) row.onClick.Invoke();
        }

        private static void ApplyFrame(Image source, Image image)
        {
            image.type = source.type;
            image.sprite = source.sprite;
            image.color = source.color;
            image.material = source.material;
        }

        private TextMeshProUGUI Label(Transform parent, string text, float x, float y, float w, float h, float size)
        {
            var label = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.rectTransform.sizeDelta = new Vector2(w, h);
            label.font = font.font;
            label.fontSharedMaterial = font.fontSharedMaterial;
            label.color = font.color;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * .62f;
            label.enableAutoSizing = true;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }

    internal sealed class FloorButton : Button
    {
        internal Action<bool> OnFocus;
        public override void OnSelect(BaseEventData data) { base.OnSelect(data); OnFocus?.Invoke(true); }
        public override void OnDeselect(BaseEventData data) { base.OnDeselect(data); OnFocus?.Invoke(false); }
        public override void OnPointerEnter(PointerEventData data)
        {
            base.OnPointerEnter(data);
            if (IsInteractable() && EventSystem.current != null && !EventSystem.current.alreadySelecting) Select();
        }
    }
}
