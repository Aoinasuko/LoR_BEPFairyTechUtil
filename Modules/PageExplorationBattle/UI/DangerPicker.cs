using System;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BEPFTU.PageExplorationBattle.ExplorationUI;

namespace BEPFTU.PageExplorationBattle
{
    // Reuse the game's pause modal so its input manager also blocks the underlying library.
    internal sealed class DangerPicker : MonoBehaviour
    {
        private static DangerPicker current;
        private static int danger = 1;
        private static readonly Color BossColor = new Color32(255, 82, 82, 255);
        private readonly Button[] choices = new Button[7];
        private readonly Image[] marks = new Image[7];
        private Button back, start;
        private GameObject nativeButtons, priorSelection;
        private bool priorVisibility;
        private TextMeshProUGUI template, selection, stats, hint;
        private int navigationFrame;

        internal static void Open()
        {
            var manager = SingletonBehavior<UIPopupWindowManager>.Instance;
            if (current || !manager || manager.AllCheckOpen() || UI.UIController.Instance.AllCheckOpen()
                || UIAlarmPopup.instance.IsOpened()) return;
            var panel = (UIEscPanel)manager.popupPanels[(int)UIPopupType.Esc];
            var selected = EventSystem.current?.currentSelectedGameObject;
            manager.OpenUI(UIPopupType.Esc);
            try
            {
                var root = Box(panel.transform, "Exploration Invitation", 0, 0, 0, 0);
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.gameObject.AddComponent<Image>().color = Color.clear;
                current = root.gameObject.AddComponent<DangerPicker>();
                current.priorSelection = selected;
                current.Build(panel);
            }
            catch
            {
                manager.CloseUI(UIPopupType.Esc);
                throw;
            }
        }

        internal static void Close()
        {
            if (current) SingletonBehavior<UIPopupWindowManager>.Instance.CloseUI(UIPopupType.Esc);
        }

        private void OnDisable()
        {
            if (current != this) return;
            current = null;
            if (nativeButtons) nativeButtons.SetActive(priorVisibility);
            if (EventSystem.current && !EventSystem.current.alreadySelecting)
                EventSystem.current.SetSelectedGameObject(priorSelection && priorSelection.activeInHierarchy ? priorSelection : null);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Build(UIEscPanel panel)
        {
            var native = panel.buttons[0];
            template = native.GetComponentInChildren<TextMeshProUGUI>(true);
            nativeButtons = native.transform.parent.gameObject;
            priorVisibility = nativeButtons.activeSelf;
            nativeButtons.SetActive(false);

            Label(transform, Title, 0, 270, 900, 64, 47);
            Label(transform, Text($"同じ危険度の通常接待で{ExplorationData.BossThreshold}勝すると、次の接待にボスが出現します。",
                $"Choose a threat level. Every {ExplorationData.BossThreshold} regular wins at that level unlock a boss battle."),
                0, 209, 1000, 40, 24);
            var icons = UISpriteDataManager.instance._bookGradeFilterIcon;
            var data = Exploration.Session.Data;
            for (int i = 0; i < choices.Length; i++)
            {
                int grade = i + 1;
                bool boss = data.BossReady(grade);
                var button = ActionButton("Danger " + grade, (i - 3) * 128, 96, 120, 152, () => SelectDanger(grade));
                var icon = Box(button.transform, "Icon", 0, 34, 70, 70).gameObject.AddComponent<Image>();
                icon.sprite = icons[i].icon;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                var name = Label(button.transform, Exploration.DangerName(grade), 0, -18, 114, 32, 22);
                var progress = Label(button.transform, boss ? "BOSS" : $"{data.Wins(grade)} / {ExplorationData.BossThreshold}",
                    0, -50, 114, 26, 20);
                if (boss) icon.color = name.color = progress.color = BossColor;
                var mark = Box(button.transform, "Selected", 0, -74, 118, 4).gameObject.AddComponent<Image>();
                mark.color = UIColorManager.Manager.GetUIColor(UIColor.Highlighted);
                mark.raycastTarget = false;
                marks[i] = mark;
                choices[i] = button;
            }
            selection = Label(transform, "", 0, -12, 900, 44, 30);
            stats = Label(transform, "", 0, -57, 940, 32, 23);
            Label(transform, Text("コアページ  ", "Key pages  ") + Exploration.CoreCount + " / " + ExplorationData.Capacity
                + Text("      バトルページ  ", "      Combat pages  ") + Exploration.CardCount + " / " + ExplorationData.Capacity,
                0, -98, 895, 36, 25);
            hint = Label(transform, "", 0, -140, 914, 32, 21);
            Label(transform, Text("本編に戻るには、図書館の拡張メニュー（N）から再び「ページ探索バトル」を選択します。",
                "To return to the campaign, choose Page Exploration Battle again in the library menu (N)."), 0, -177, 914, 30, 21);
            back = ActionButton("Back", -190, -253, 300, 64, Close);
            start = ActionButton("Challenge", 166, -253, 346, 64, Launch);
            Label(back.transform, Text("戻る", "Back"), 0, 0, 280, 55, 32);
            Label(start.transform, Text("挑戦開始", "Start challenge"), 0, 0, 320, 55, 34);
            for (int i = 0; i < choices.Length; i++)
                Navigate(choices[i], back, start, choices[(i + 6) % 7], choices[(i + 1) % 7]);
            SelectDanger(danger);
            choices[danger - 1].Select();
            navigationFrame = Time.frameCount;
        }

        private void SelectDanger(int grade)
        {
            danger = grade;
            for (int i = 0; i < marks.Length; i++)
                marks[i].enabled = i + 1 == grade;
            Navigate(back, choices[danger - 1], choices[danger - 1], start, start);
            Navigate(start, choices[danger - 1], choices[danger - 1], back, back);
            bool boss = Exploration.Session.Data.BossReady(danger);
            var count = ExplorationGenerator.GuestCount(danger);
            selection.color = boss ? BossColor : template.color;
            selection.text = Exploration.DangerName(danger) + (boss
                ? Text("  /  BOSS戦  ゲスト3名（ボス1名・手下2名）", "   /   BOSS   /   3 guests (1 boss + 2 escorts)")
                : Text($"  /  ゲスト {count.Min}～{count.Max}名", $"   /   {count.Min}–{count.Max} guests"));
            int tenths = ExplorationGenerator.GuestStatTenths(danger);
            stats.text = Text("敵の体力・混乱抵抗値 ", "Enemy HP and Stagger Resist ") + Multiplier(tenths);
            if (boss)
                stats.text += Text($"  /  ボスのみさらに×2（計{Multiplier(tenths * 2)}）",
                    $"   /   Doubled for the boss only ({Multiplier(tenths * 2)} total)");
            int maxGuests = boss ? 3 : count.Max;
            bool nearLimit = Exploration.CoreCount > ExplorationData.Capacity - maxGuests ||
                Exploration.CardCount > ExplorationData.Capacity - 9 * maxGuests;
            hint.text = nearLimit
                ? Text("上限を超えた分は獲得できません。挑戦前に一覧で本編へ移す（Z）か、売却（Ctrl）してください。",
                    "Rewards above the limit are lost. Move pages to the campaign (Z) or sell them (Ctrl) before starting.")
                : Text("一覧でページにカーソルを合わせて Z で本編へ移動、Ctrl で売却。絞り込み中は Shift + Ctrl で一括売却。",
                    "Hover a page and press Z to move it to the campaign or Ctrl to sell it. Shift + Ctrl sells filtered results.");
        }

        private static string Multiplier(int tenths) => $"×{tenths / 10}.{tenths % 10}";

        private static void Launch()
        {
            Close();
            if (!Exploration.Active || Reception.Active) return;
            try
            {
                Exploration.Start(danger);
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Invite);
            }
            catch (Exception ex) { Report(ex); }
        }

        private Button ActionButton(string name, float x, float y, float width, float height, Action action)
        {
            var rect = Box(transform, name, x, y, width, height);
            var frame = rect.gameObject.AddComponent<Image>();
            frame.color = new Color32(220, 178, 100, 255);
            var inset = Box(rect, "Inset", 0, 0, width - 4, height - 4).gameObject.AddComponent<Image>();
            inset.color = new Color32(19, 16, 15, 240);
            inset.raycastTarget = false;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            var colors = button.colors;
            colors.normalColor = new Color(.48f, .46f, .43f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(.65f, .62f, .55f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                if (!isActiveAndEnabled || UIAlarmPopup.instance.IsOpened()) return;
                navigationFrame = Time.frameCount;
                UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
                action();
            });
            return button;
        }

        private static void Navigate(Button button, Button up, Button down, Button left, Button right) =>
            button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up,
                selectOnDown = down, selectOnLeft = left, selectOnRight = right };

        // The mouse input profile doesn't map arrow keys to UI navigation.
        private void LateUpdate()
        {
            if (!EventSystem.current || UIAlarmPopup.instance.IsOpened() || EventSystem.current.alreadySelecting) return;
            var target = EventSystem.current.currentSelectedGameObject;
            if (!target || !target.transform.IsChildOf(transform))
            {
                choices[danger - 1].Select();
                return;
            }
            var button = target.GetComponent<Button>();
            if (!button || navigationFrame == Time.frameCount || UIControlManager.isControllerInput) return;
            var nav = button.navigation;
            if (Input.GetKeyDown(KeyCode.UpArrow)) nav.selectOnUp?.Select();
            else if (Input.GetKeyDown(KeyCode.DownArrow)) nav.selectOnDown?.Select();
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) nav.selectOnLeft?.Select();
            else if (Input.GetKeyDown(KeyCode.RightArrow)) nav.selectOnRight?.Select();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) button.onClick.Invoke();
        }

        private TextMeshProUGUI Label(Transform parent, string value, float x, float y, float w, float h, float size)
        {
            var label = Box(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.rectTransform.sizeDelta = new Vector2(w, h);
            label.font = template.font;
            label.fontSharedMaterial = template.fontSharedMaterial;
            label.color = template.color;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * .55f;
            label.enableAutoSizing = true;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

    }
}
