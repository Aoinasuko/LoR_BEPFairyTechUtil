using System;
using System.Collections.Generic;
using BEPFTU.Base;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PackageChecks")]

namespace BEPFTU.DevAnimationEditer
{
    public sealed class AnimationEditorInitializer : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string owner = ModPaths.PackageId + ".DevAnimationEditer";
            if (!Harmony.HasAnyPatches(owner)) new Harmony(owner).PatchAll(typeof(AnimationEditorInitializer).Assembly);
        }

        public static void Open()
        {
            var popups = SingletonBehavior<UIPopupWindowManager>.Instance;
            if (!popups || popups.AllCheckOpen() || AnimationEditor.Current) return;
            var panel = (UIEscPanel)popups.popupPanels[(int)UIPopupType.Esc];
            popups.OpenUI(UIPopupType.Esc);
            try
            {
                var root = AnimationEditor.Box(panel.transform, "BEPFTU.DevAnimationEditer", 0, 0, 0, 0);
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .94f);
                root.gameObject.AddComponent<AnimationEditor>().Build(panel);
            }
            catch
            {
                popups.CloseUI(UIPopupType.Esc);
                throw;
            }
        }
    }

    [HarmonyPatch(typeof(UIPopupWindowManager), nameof(UIPopupWindowManager.OnESC))]
    internal static class EditorEscape
    {
        private static bool Prefix()
        {
            if (!AnimationEditor.Current) return true;
            AnimationEditor.Current.Back();
            return false;
        }
    }

    internal sealed partial class AnimationEditor : MonoBehaviour
    {
        internal static AnimationEditor Current { get; private set; }
        private GameObject stock;
        private bool wasVisible, wasRunningInBackground, shiftHeld, idle;
        private float rest;
        private int lastRow = -1;
        private const int PageSize = 5;
        private EditorSurface surface;
        private RectTransform stage;
        private TextMeshProUGUI title, rangeLabel, stepLabel;
        private static string draftTitle;
        private GameObject previousSelection;
        private RectTransform board, timeline, controls, modal;
        private TextMeshProUGUI font, status, fileLabel, clockLabel, playLabel, kindLabel;
        private Image background, glow, progressBar, playhead;
        private PreviewStage preview;
        private int selected;
        private float cursor;
        private float rate = 1f;
        private enum InspectorTab { Motion, Impact, Image, Style, Fade, Sound }
        private static readonly int[] Distances = { 7, 14, 28, 42 };
        private int distance;
        private TextMeshProUGUI distanceLabel;
        private InspectorTab tab;
        private bool playing, loop, endKey;
        private int nextSound;
        private bool AtImageEnd => tab == InspectorTab.Image && endKey &&
            Mathf.Approximately(cursor, Mathf.Min(Total, StartOf(selected) + Step.Lifetime));
        private bool EditingFade => tab == InspectorTab.Fade && Step.Fade > 0 && Step.Image.Length > 0;
        private float FadeMidpoint => Mathf.Min(StartOf(draft.Steps.Count), StartOf(selected) + Step.Hold + Step.Fade * .5f);
        private List<VanillaAnimation> vanilla;

        // Preserve a draft across close/reopen, even if another stock popup closes Esc.
        private static AttackAnimation draft = NewAnimation();
        private static string filename;
        private static bool dirty;
        private AnimationStep Step => draft.Steps[selected];
        private static string T(string jp, string en) => TextDataModel.CurrentLanguage == "jp" ? jp : en;
        private static AttackAnimation NewAnimation() => AttackAnimation.Create(new List<AnimationStep> {
            new AnimationStep { Pose = ActionDetail.Move, Move = CharMoveState.MoveForward, Distance = 2, Duration = .3f },
            new AnimationStep { Timing = EffectTiming.PRE, VisualTiming = EffectTiming.PRE, Duration = .35f },
            new AnimationStep { Pose = ActionDetail.Default, Move = CharMoveState.MoveBack, Distance = 2, Duration = .3f }
        });

        internal void Build(UIEscPanel panel)
        {
            Current = this;
            var template = panel.buttons[0];
            font = template.GetComponentInChildren<TextMeshProUGUI>(true);
            background = template.transform.Find("[Image]Bg").GetComponent<Image>();
            glow = template.transform.Find("[Image]TitleFrame").GetComponent<Image>();
            stock = template.transform.parent.gameObject;
            wasVisible = stock.activeSelf;
            previousSelection = EventSystem.current.currentSelectedGameObject;
            stock.SetActive(false);
            EventSystem.current.SetSelectedGameObject(null);

            wasRunningInBackground = Application.runInBackground;
            Application.runInBackground = true;
            surface = new EditorSurface();
            board = surface.Board;
            BuildEditor();
            BuildPreview();
            Select(0);
            Stop();
        }

        private void BuildEditor()
        {
            var emblem = Box(board, "Speed die", -427, 433, 43, 43).gameObject.AddComponent<Image>();
            emblem.sprite = UISpriteDataManager.instance.GetBookStatsIcon(UIBookStatsIconType.SpeedDice)?.icon;
            emblem.preserveAspect = true;
            Label(board, T("ダイス攻撃アニメーション", "Dice attack animation"), -221, 433, 340, 53, 30).color = Gold;
            fileLabel = Label(board, "", 220, 433, 447, 48, 23);
            Line(board, 0, 396, 898);
            Button(board, T("新規", "New"), -394, 351, 112, () => Replace(() => Load(NewAnimation(), null, false)));
            Button(board, T("バニラから", "Vanilla"), -236, 351, 180, SelectVanilla);
            Button(board, T("作例", "Examples"), -71, 351, 126, SelectExample);
            Button(board, T("開く", "Open"), 62, 351, 116, () => Replace(OpenFile));
            Button(board, T("保存", "Save"), 191, 351, 118, () => Save(false));
            Button(board, T("C#出力", "Export C#"), 356, 351, 188, () => Save(true));
            Line(board, 0, 307, 898);
            kindLabel = Button(board, "", -277, 260, 344, SelectKind);
            kindLabel.color = Gold;
            Line(board, -80, -48, 2, 674);
            Line(board, 0, -400, 898);
            status = Label(board, T("ゲーム画面の「再生」でプレビューします。", "Use Play in the game to preview."),
                0, -437, 898, 55, 23);
            status.enableWordWrapping = true;
        }

        private void BuildPreview()
        {
            stage = Box(transform, "Keter preview", 0, 0, 1600, 900);
            Fit();
            preview = new PreviewStage(stage);
            var header = Box(stage, "Title", 0, 408, 1600, 84);
            header.gameObject.AddComponent<Image>().color = new Color(.03f, .023f, .018f, .88f);
            Line(header, 0, -41, 1600);
            Label(header, T("総記の階", "Floor of General Works"), -672, 0, 226, 50, 30).color = Gold;
            Line(header, -543, 0, 2, 40);
            title = Label(header, "", -252, 0, 520, 55, 29);
            title.alignment = TextAlignmentOptions.MidlineLeft;
            rangeLabel = Label(header, "", 104, 0, 184, 55, 25);
            distanceLabel = Button(header, "", 294, 0, 176, () =>
            {
                distance = (distance + 1) % Distances.Length;
                UpdateDistance();
                RefreshClock();
            });
            ResetDistance();
            rangeLabel.color = Gold;
            Button(header, T("編集を表示", "Show editor"), 500, 0, 194, () => surface.Window.Activate());
            Button(header, T("閉じる", "Close"), 690, 0, 155, Close);

            var bar = Box(stage, "Playback", 0, -395, 1600, 110);
            bar.gameObject.AddComponent<Image>().color = new Color(.03f, .023f, .018f, .91f);
            var rail = Box(bar, "Scrub", 0, 49, 1600, 32);
            rail.gameObject.AddComponent<Image>().color = Color.clear;
            Line(rail, 0, 0, 1600, 7).color = new Color(.28f, .23f, .18f);
            progressBar = Line(rail, -800, 0, 1600, 7);
            progressBar.rectTransform.pivot = new Vector2(0, .5f);
            rail.gameObject.AddComponent<Scrubber>().Seek = Seek;

            playLabel = Button(bar, "", -676, -4, 182, PlayPause, false, 58);
            Button(bar, T("停止", "Stop"), -492, -4, 156, Stop, false, 58);
            var repeat = Button(bar, T("反復 OFF", "Loop OFF"), -307, -4, 180, null, false, 58);
            repeat.GetComponentInParent<Button>().onClick.AddListener(() =>
            {
                loop = !loop;
                repeat.text = T("反復 ", "Loop ") + (loop ? "ON" : "OFF");
            });
            var speed = Button(bar, "× 1", -126, -4, 146, null, false, 58);
            speed.GetComponentInParent<Button>().onClick.AddListener(() =>
            {
                rate = rate == 1 ? .5f : rate == .5f ? .25f : 1f;
                speed.text = "× " + rate;
            });
            stepLabel = Label(bar, "", 162, -4, 366, 55, 26);
            stepLabel.color = Gold;
            Line(bar, 380, -4, 2, 42);
            clockLabel = Label(bar, "", 585, -4, 360, 55, 28);
        }

        private void ResetDistance()
        {
            distance = draft.Kind == AttackKind.Ranged ? 2 : draft.IsArea ? 1 : 0;
            UpdateDistance();
        }

        private void UpdateDistance()
        {
            distanceLabel.text = T("距離  ", "Distance  ") + Distances[distance];
        }

        private void Fit()
        {
            var size = ((RectTransform)transform).rect.size;
            if (size.x > 0 && size.y > 0)
                stage.localScale = Vector3.one * Mathf.Min(size.x / 1600, size.y / 900);
        }

        private void OnRectTransformDimensionsChange() { if (stage) Fit(); }

        private void Close() => SingletonBehavior<UIPopupWindowManager>.Instance.CloseUI(UIPopupType.Esc);

        internal void Back()
        {
            if (modal) { Dismiss(); return; }
            Close();
        }

        private void OnDisable()
        {
            if (Current != this) return;
            Current = null;
            if (stock) stock.SetActive(wasVisible);
            var events = EventSystem.current;
            if (events && !events.alreadySelecting) events.SetSelectedGameObject(previousSelection && previousSelection.activeInHierarchy ? previousSelection : null);
            Application.runInBackground = wasRunningInBackground;
            surface?.Dispose();
            preview?.Dispose();
            draft.ReleaseImages();
            if (gameObject.activeSelf) gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Run(Action action)
        {
            try { action?.Invoke(); }
            catch (Exception e)
            {
                Dismiss();
                status.text = T("処理できませんでした   ", "Could not complete action   ") + e.GetBaseException().Message;
                Debug.LogWarning("[BEPFTU.DevAnimationEditer] " + e);
            }
        }

        private void Select(int index)
        {
            playing = idle = false;
            rest = 0f;
            selected = index;
            preview.Silence();
            cursor = EditingFade ? FadeMidpoint : Mathf.Min(Total, StartOf(index) + (tab == InspectorTab.Image && endKey ? Step.Lifetime : 0));
            nextSound = index;
            Draw();
        }

        private void Edited()
        {
            dirty = true;
            Select(selected);
        }

        private void Draw()
        {
            surface.Repaint = true;
            kindLabel.text = rangeLabel.text = KindName(draft.Kind);
            title.text = filename == null ? draftTitle ?? T("攻撃プレビュー", "Attack preview") : AnimationStore.Identifier(filename);
            fileLabel.text = (dirty ? "*  " : "") + (filename == null ? draftTitle ?? T("未保存のアニメーション", "Untitled animation")
                : "ActionScript = " + AnimationStore.Identifier(filename));
            DrawTimeline();
            DrawControls();
            RefreshClock();
        }

        private static float Duration(int index) => Mathf.Max(.025f, draft.Steps[index].Duration);
        private static float StartOf(int index)
        {
            float time = 0;
            for (int i = 0; i < index; i++) time += Duration(i);
            return time;
        }

        private float Total
        {
            get
            {
                float duration = StartOf(draft.Steps.Count);
                int hit = draft.Steps.FindIndex(s => s.Timing != EffectTiming.NONE);
                if (hit < 0 || draft.Steps[hit].Knockback <= 0) return duration;
                float impact = StartOf(hit + (draft.Steps[hit].Timing == EffectTiming.POST ? 1 : 0));
                return Mathf.Max(duration, impact + .24f);
            }
        }

        private void PlayPause()
        {
            if (!playing && (cursor >= Total || AtImageEnd || EditingFade && Mathf.Approximately(cursor, FadeMidpoint)))
                cursor = 0;
            playing = !playing;
            if (playing)
            {
                if (cursor <= 0) StartPass();
                TriggerSounds();
            }
            else preview.Silence();
            idle = false;
            rest = 0f;
            RefreshClock();
        }

        private void StartPass()
        {
            nextSound = 0;
            preview.Reroll();
        }

        private void TriggerSounds()
        {
            while (nextSound < draft.Steps.Count && StartOf(nextSound) <= cursor + .00001f)
            {
                var step = draft.Steps[nextSound++];
                if (step.Sound.Length > 0 && !preview.PlaySound(step))
                {
                    status.text = T("再生できない効果音   ", "Unable to play sound   ") + step.Sound;
                    surface.Repaint = true;
                }
            }
        }

        private void Stop()
        {
            preview.Silence();
            playing = false;
            cursor = rest = 0f;
            idle = true;
            RefreshClock();
        }

        private void Seek(float fraction)
        {
            playing = idle = false;
            rest = 0f;
            cursor = Total * Mathf.Clamp01(fraction);
            preview.Silence();
            nextSound = 0;
            while (nextSound < draft.Steps.Count && StartOf(nextSound) < cursor - .00001f) nextSound++;
            RefreshClock();
        }

        private void RefreshClock()
        {
            int index = 0;
            float time = cursor;
            while (index + 1 < draft.Steps.Count && time + .00001f >= Duration(index))
                time -= Duration(index++);
            bool ending = !playing && AtImageEnd && Mathf.Approximately(cursor, StartOf(selected + 1));
            if (ending) index = selected;
            progressBar.rectTransform.sizeDelta = new Vector2(1600 * cursor / Total, 7);
            int row = index - selected / PageSize * PageSize;
            bool visible = !idle && row >= 0 && row < PageSize;
            if (visible != playhead.enabled || visible && row != lastRow)
            {
                lastRow = row;
                playhead.enabled = visible;
                playhead.rectTransform.anchoredPosition = new Vector2(-175, 178 - row * 84);
                surface.Repaint = true;
            }
            playLabel.text = playing ? T("一時停止", "Pause") : T("再生", "Play");
            clockLabel.text = $"{cursor:0.00}  /  {Total:0.00} s";
            stepLabel.text = idle ? T("待機", "Ready") : $"#{index + 1:D2}     {draft.Steps[index].Pose}";
            preview.Show(draft, index, Distances[distance], idle ? -1f : ending || cursor >= Total ? 1f : Mathf.Clamp01(time / Duration(index)),
                Mathf.Max(0, cursor - StartOf(draft.Steps.Count)));
        }

        private void Update()
        {
            if (surface == null || preview == null) return;
            if (surface.Window.Closed) { Close(); return; }
            while (Current == this && surface.Window.TryRead(out var input))
            {
                if (input.Message == 0x200 || input.Message == 0x201 || input.Message == 0x202)
                {
                    shiftHeld = input.Shift;
                    surface.Pointer(input, modal);
                }
                else Run(() => KeyInput(input));
            }
            if (Current != this) return;
            if (Application.isFocused && Input.GetKeyDown(KeyCode.Space)) PlayPause();
            if (!playing) return;
            if (rest > 0)
            {
                rest -= Time.unscaledDeltaTime;
                if (rest > 0) return;
                idle = false;
                StartPass();
            }
            if (cursor >= Total)
            {
                if (!loop) { playing = false; RefreshClock(); return; }
                // Separate successive hits, even on one-step dice with an immediate impact.
                cursor = 0;
                rest = .55f;
                idle = true;
            }
            else
            {
                cursor = Mathf.Min(Total, cursor + Time.unscaledDeltaTime * rate);
                TriggerSounds();
                if (cursor >= Total && !loop) playing = false;
            }
            RefreshClock();
        }

        private void LateUpdate()
        {
            if (surface != null && Current == this) surface.Paint();
        }
    }

    internal sealed class Scrubber : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        internal Action<float> Seek;
        public void OnPointerDown(PointerEventData data) => OnDrag(data);
        public void OnDrag(PointerEventData data)
        {
            var rect = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.pressEventCamera, out var p))
                Seek(p.x / rect.rect.width + .5f);
        }
    }
}
