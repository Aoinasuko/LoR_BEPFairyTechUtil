using System;
using System.Linq;
using LOR_DiceSystem;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.DevAnimationEditer
{
    internal sealed partial class AnimationEditor
    {
        private void DrawTimeline()
        {
            Clear(ref timeline);
            timeline = Box(board, "Timeline", -277, 0, 355, 800);
            int start = selected / PageSize * PageSize;
            playhead = Line(timeline, -175, 178, 5, 65);
            playhead.enabled = false;
            lastRow = -1;
            for (int i = start; i < Math.Min(start + PageSize, draft.Steps.Count); i++)
            {
                int index = i;
                var step = draft.Steps[i];
                var pose = step.Pose;
                string mark = step.Timing == EffectTiming.NONE ? "" : T("  命中", "  Hit");
                float y = 178 - (i - start) * 84;
                Button(timeline, "", 0, y, 340, () => Select(index), index == selected, 76);
                var icons = UISpriteDataManager.instance._cardBehaviourDetailIcons;
                bool attack = pose == ActionDetail.Slash || pose == ActionDetail.Slash2 ||
                    pose == ActionDetail.Penetrate || pose == ActionDetail.Penetrate2 ||
                    pose == ActionDetail.Hit || pose == ActionDetail.Hit2;
                if (attack)
                {
                    var detail = pose == ActionDetail.Slash || pose == ActionDetail.Slash2 ? BehaviourDetail.Slash :
                        pose == ActionDetail.Hit || pose == ActionDetail.Hit2 ? BehaviourDetail.Hit : BehaviourDetail.Penetrate;
                    var die = Box(timeline, "Attack", -136, y, 41, 41).gameObject.AddComponent<Image>();
                    die.sprite = icons[(int)detail];
                    die.preserveAspect = true;
                    die.raycastTarget = false;
                }
                Label(timeline, $"{i + 1:D2}    {pose}", 0, y + 14, 221, 32, 24);
                Label(timeline, $"{step.Duration:0.###} s{mark}", 0, y - 16, 215, 29, 21).color = Gold;
                if (!string.IsNullOrEmpty(step.Image))
                {
                    var icon = Box(timeline, "Image", 135, y, 48, 48).gameObject.AddComponent<Image>();
                    icon.sprite = AnimationStore.GetSprite(draft, step.Image);
                    icon.color = new Color(step.Red, step.Green, step.Blue);
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                }
            }
            if (start > 0) Button(timeline, "<", -131, -225, 78, () => Select(start - 1));
            if (start + PageSize < draft.Steps.Count) Button(timeline, ">", 131, -225, 78, () => Select(start + PageSize));
            Label(timeline, $"{1 + start / PageSize}  /  {1 + (draft.Steps.Count - 1) / PageSize}", 0, -225, 160, 41, 21);
            Button(timeline, T("追加", "Add"), -118, -286, 108, () => Insert(false));
            Button(timeline, T("複製", "Copy"), 0, -286, 108, () => Insert(true));
            Button(timeline, T("削除", "Delete"), 118, -286, 108, Delete);
            Button(timeline, T("上へ", "Move up"), -89, -350, 165, () => Move(-1));
            Button(timeline, T("下へ", "Move down"), 89, -350, 165, () => Move(1));
        }

        private void Insert(bool copy)
        {
            if (draft.Steps.Count >= AttackAnimation.MaxSteps)
            {
                status.text = T("手順は64個までです。", "Maximum of 64 steps.");
                return;
            }
            var step = copy ? Step.Copy() : new AnimationStep();
            step.Timing = EffectTiming.NONE;
            draft.Steps.Insert(++selected, step);
            Edited();
        }

        private void Move(int offset)
        {
            int next = selected + offset;
            if (next < 0 || next >= draft.Steps.Count) return;
            var step = Step;
            draft.Steps.RemoveAt(selected);
            draft.Steps.Insert(next, step);
            selected = next;
            Edited();
        }

        private void Delete()
        {
            if (draft.Steps.Count == 1) return;
            bool reassign = Step.Timing != EffectTiming.NONE;
            draft.Steps.RemoveAt(selected);
            selected = Mathf.Min(selected, draft.Steps.Count - 1);
            if (reassign) Step.Timing = EffectTiming.PRE;
            draft.PruneImages();
            Edited();
        }

        private void DrawControls()
        {
            Clear(ref controls);
            controls = Box(board, "Inspector", 189, -48, 500, 710);
            string heading = T("手順 ", "Step ") + (selected + 1) + " / " + draft.Steps.Count;
            Label(controls, heading + "     " + Step.Pose, 0, 330, 485, 45, 27).color = Gold;
            void Tab(InspectorTab page, string caption, int x) => Button(controls, caption, x, 265, 77,
                () => { tab = page; Select(selected); }, tab == page);
            Tab(InspectorTab.Motion, T("動作", "Motion"), -205);
            Tab(InspectorTab.Impact, T("命中", "Impact"), -123);
            Tab(InspectorTab.Image, T("画像", "Image"), -41);
            Tab(InspectorTab.Style, T("補正", "Style"), 41);
            Tab(InspectorTab.Fade, T("消去", "Fade"), 123);
            Tab(InspectorTab.Sound, T("効果音", "Sound"), 205);
            switch (tab)
            {
                case InspectorTab.Impact: DrawImpactControls(); break;
                case InspectorTab.Image: DrawImageControls(); break;
                case InspectorTab.Style: DrawStyleControls(); break;
                case InspectorTab.Fade: DrawFadeControls(); break;
                case InspectorTab.Sound: DrawSoundControls(); break;
                default: DrawMotionControls(); break;
            }
        }

        private void Choice(string name, int y, string value, Action action)
        {
            Label(controls, name, -162, y, 166, 50, 23);
            Button(controls, value, 86, y, 312, action);
        }

        private void Number(string name, int y, float value, float delta, float min, float max, Action<float> set)
        {
            void Adjust(int sign)
            {
                bool fast = shiftHeld;
                float next = Mathf.Clamp(value + sign * delta * (fast ? 10 : 1), min, max);
                set(Mathf.Round(next * 1000f) / 1000f);
                Edited();
            }
            Label(controls, name, -162, y, 166, 50, 23);
            Button(controls, "-", -35, y, 70, () => Adjust(-1));
            Label(controls, value.ToString("0.###"), 86, y, 163, 46, 25).color = Gold;
            Button(controls, "+", 207, y, 70, () => Adjust(1));
        }

        private static string TimingText(EffectTiming timing) => timing == EffectTiming.PRE ? T("開始時", "Start")
            : timing == EffectTiming.POST ? T("終了時", "End") : T("なし", "None");

        private void DrawMotionControls()
        {
            Choice(T("姿勢", "Pose"), 202, Step.Pose.ToString(), () =>
                Pick(T("姿勢", "Pose"), Enum.GetValues(typeof(ActionDetail)).Cast<ActionDetail>().Where(p => p != ActionDetail.NONE).ToList(),
                    p => p.ToString(), p => { Step.Pose = p; Edited(); }));
            Choice(T("移動", "Movement"), 142, Step.Move.ToString(), () =>
                Pick(T("移動", "Movement"), AnimationStep.Moves, m => m.ToString(), m => { Step.Move = m; Edited(); }));
            Number(T("時間（秒）", "Duration (s)"), 82, Step.Duration, .025f, 0, 5, v => Step.Duration = v);
            Number(T("距離", "Distance"), 22, Step.Distance, .1f, 0, 30, v => Step.Distance = v);
            Number(T("移動速度", "Speed"), -38, Step.Speed, .1f, .5f, 8, v => Step.Speed = v);
            Choice(T("向きの更新", "Turn after"), -98, Step.Turn ? "ON" : "OFF", () => { Step.Turn = !Step.Turn; Edited(); });
            Choice(T("命中", "Impact"), -158, TimingText(Step.Timing), () =>
            {
                tab = InspectorTab.Impact;
                Select(selected);
            });
            Choice(T("エフェクト", "Effect"), -218, string.IsNullOrEmpty(Step.Effect) ? T("ダイス既定", "Die default") : Step.Effect, SelectEffect);
            Choice(T("発生", "Trigger"), -278, TimingText(Step.VisualTiming), () =>
            {
                Step.VisualTiming = Step.VisualTiming == EffectTiming.NONE ? EffectTiming.PRE :
                    Step.VisualTiming == EffectTiming.PRE ? EffectTiming.POST : EffectTiming.NONE;
                Edited();
            });
            Hint(T("Shift で10倍刻み   変更はすぐに反映", "Shift ×10   ·   Live preview"));
        }

        private void DrawImpactControls()
        {
            var current = draft.Steps.First(s => s.Timing != EffectTiming.NONE);
            Label(controls, T("命中する手順   ", "Impact at step    ") + (draft.Steps.IndexOf(current) + 1)
                + "   " + TimingText(current.Timing), 0, 198, 470, 45, 24).color = Gold;
            void Set(EffectTiming when)
            {
                Step.Knockback = current.Knockback;
                current.Timing = EffectTiming.NONE;
                Step.Timing = when;
                Edited();
            }
            Button(controls, T("開始時", "Start"), -123, 135, 235, () => Set(EffectTiming.PRE), Step.Timing == EffectTiming.PRE);
            Button(controls, T("終了時", "End"), 123, 135, 235, () => Set(EffectTiming.POST), Step.Timing == EffectTiming.POST);
            if (Step != current)
            {
                Label(controls, T("開始時か終了時を選んで、この手順に命中を移します", "Choose Start or End to move the impact here."),
                    0, 45, 478, 60, 22);
                Button(controls, T("今の命中へ", "Go to impact"), 0, -46, 300, () => Select(draft.Steps.IndexOf(current)));
                return;
            }
            Line(controls, 0, 80, 465);
            Label(controls, T("ノックバック", "Knockback"), 0, 32, 440, 50, 26).color = Gold;
            bool custom = Step.Knockback >= 0;
            Button(controls, T("ゲーム既定", "Game default"), -123, -26, 235, () => { Step.Knockback = -1; Edited(); }, !custom);
            Button(controls, T("指定距離", "Fixed distance"), 123, -26, 235, () =>
            {
                if (!custom) { Step.Knockback = 4.5f; Edited(); }
            }, custom);
            if (custom)
            {
                Number(T("距離", "Distance"), -98, Step.Knockback, .5f, 0, 30, v => Step.Knockback = v);
                Label(controls, T("0 で押し出しなし   最大 30", "0 disables pushback   ·   Max 30"), 0, -154, 455, 42, 22);
            }
            Button(controls, T("命中後を表示", "Show recoil"), 0, -233, 340, () =>
            {
                Seek((StartOf(selected) + (Step.Timing == EffectTiming.POST ? Duration(selected) : 0) + .24f) / Total);
            });
            Hint(T("壁に達するとそこで止まります", "Walls limit pushback"));
        }

        private void SelectEffect()
        {
            var names = ItemXmlDataList.instance.GetCardList().Where(p => p?.DiceBehaviourList != null && !LorId.IsModId(p.workshopID))
                .SelectMany(p => p.DiceBehaviourList).Select(d => d?.EffectRes)
                .Where(s => !string.IsNullOrEmpty(s)).Concat(draft.Steps.Select(s => s.Effect))
                .Distinct().OrderBy(s => s).ToList();
            if (!names.Contains("")) names.Insert(0, "");
            Pick(T("攻撃エフェクト", "Attack effect"), names, s => string.IsNullOrEmpty(s) ? T("ダイス既定", "Die default") : s,
                s => { Step.Effect = s; if (Step.VisualTiming == EffectTiming.NONE) Step.VisualTiming = EffectTiming.PRE; Edited(); },
                T("エフェクト名で検索", "Search effects"));
        }

        private void Hint(string value) => Label(controls, value, 0, -335, 490, 42, 21).color = Gold;

        private void DrawImageControls()
        {
            Button(controls, T("読み込み", "Import"), -162, 202, 155, ImportImage);
            Button(controls, T("素材一覧", "Images"), 0, 202, 150, () =>
            {
                if (draft.Images.Count > 0)
                    Pick(T("素材一覧", "Images"), draft.Images, i => i.Name, i => AssignImage(i.Name));
            });
            Button(controls, T("解除", "Clear"), 162, 202, 155, () => AssignImage(""));
            if (string.IsNullOrEmpty(Step.Image))
            {
                Label(controls, T("PNG・JPEG を読み込んでください", "Import a PNG or JPEG"), 0, 72, 470, 62, 26);
                Label(controls, "4096 × 4096    /    8 MiB", 0, 9, 460, 50, 24).color = Gold;
                return;
            }
            Label(controls, Step.Image, -122, 142, 230, 50, 24);
            Button(controls, Step.Follow ? T("キャラ追従", "Follow actor") : T("発生位置に固定", "Lock at spawn"),
                122, 142, 235, () => { Step.Follow = !Step.Follow; Edited(); });
            Choice(T("基準位置", "Anchor"), 82, Step.Projectile ? T("使用者 → 相手", "Attacker → Target") :
                Step.OnTarget ? T("相手", "Target") : T("使用者", "Attacker"), () =>
            {
                if (Step.Projectile) Step.Projectile = false;
                else if (Step.OnTarget) Step.OnTarget = false;
                else Step.Projectile = Step.OnTarget = true;
                Edited();
            });
            Button(controls, T("開始", "Start"), -123, 22, 235, () => { endKey = false; Select(selected); }, !endKey);
            Button(controls, T("終了", "End"), 123, 22, 235, () => { endKey = true; Select(selected); }, endKey);
            var key = endKey ? Step.To : Step.From;
            void Set(ImageKey k) { if (endKey) Step.To = k; else Step.From = k; }
            Number("X", -38, key.X, .05f, -10, 10, v => { key.X = v; Set(key); });
            Number("Y", -98, key.Y, .05f, -10, 10, v => { key.Y = v; Set(key); });
            Number(T("大きさ", "Size"), -158, key.Scale, .05f, .05f, 10, v => { key.Scale = v; Set(key); });
            Number(T("回転（度）", "Angle"), -218, key.Angle, 5, -3600, 3600, v => { key.Angle = v; Set(key); });
            Number(T("不透明度", "Opacity"), -278, key.Opacity, .05f, 0, 1, v => { key.Opacity = v; Set(key); });
            Hint(T("Shift で10倍刻み   総記の階では 1 = 距離 4.5", "Shift ×10   ·   1 unit = 4.5 on Keter"));
        }

        private void DrawStyleControls()
        {
            var tint = new Color(Step.Red, Step.Green, Step.Blue);
            Line(controls, -208, 202, 48, 34).color = tint;
            Label(controls, "#" + ColorUtility.ToHtmlStringRGB(tint), -105, 202, 145, 44, 24);
            Button(controls, T("色をリセット", "Reset tint"), 119, 202, 243,
                () => { Step.Red = Step.Green = Step.Blue = 1; Edited(); });
            Number(T("赤", "Red"), 142, Step.Red, .05f, 0, 1, v => Step.Red = v);
            Number(T("緑", "Green"), 82, Step.Green, .05f, 0, 1, v => Step.Green = v);
            Number(T("青", "Blue"), 22, Step.Blue, .05f, 0, 1, v => Step.Blue = v);
            Number(T("加算角度・下限", "Min offset °"), -38, Step.AngleMin, 5, -360, Step.AngleMax, v => Step.AngleMin = v);
            Number(T("加算角度・上限", "Max offset °"), -98, Step.AngleMax, 5, Step.AngleMin, 360, v => Step.AngleMax = v);
            Number(T("表示（秒）", "Hold (s)"), -158, Step.Hold, .025f, 0, 5, v => Step.Hold = v);
            Number(T("フェード（秒）", "Fade out (s)"), -218, Step.Fade, .025f, 0, 5, v => Step.Fade = v);
            Label(controls, Step.Hold + Step.Fade > 0
                ? T("画像の長さ   ", "Image length    ") + Step.Lifetime.ToString("0.###") + " s"
                : T("両方 0 で手順の長さに合わせます", "Set both to 0 to use the step duration"), 0, -278, 476, 45, 22);
            Hint(T("角度は発生時に範囲内から抽選します", "Random angle offset chosen once per step"));
        }

        private void DrawFadeControls()
        {
            void Mode(FadeMode mode, string title, int x) => Button(controls, title, x, 202, 155, () =>
            {
                if (Step.FadeMode == mode) return;
                Step.FadeMode = mode;
                if (mode != FadeMode.Uniform && Step.Fade == 0f)
                {
                    // Preserve the hold, including images that span several steps.
                    float remaining = Duration(selected) - Step.Hold;
                    Step.Fade = remaining > 0f ? Mathf.Min(.25f, remaining) : .25f;
                }
                Edited();
            }, Step.FadeMode == mode);
            Mode(FadeMode.Uniform, T("全体", "Uniform"), -163);
            Mode(FadeMode.Wipe, T("方向", "Wipe"), 0);
            Mode(FadeMode.Particles, T("粒子", "Particles"), 163);
            Number(T("表示（秒）", "Hold (s)"), 148, Step.Hold, .025f, 0, 5, v => Step.Hold = v);
            Number(T("消去（秒）", "Fade out (s)"), 94, Step.Fade, .025f, 0, 5, v => Step.Fade = v);
            string note = T("消去時間を短くすると速く消えます", "Shorter fade times erase the image faster.");
            if (string.IsNullOrEmpty(Step.Image))
                note = T("画像タブで素材を指定してください", "Choose an image on the Image tab.");
            else if (Step.Fade == 0f)
                note = T("消去時間が 0 の場合は一瞬で消えます", "At 0 seconds the image vanishes instantly.");
            else if (StartOf(selected) + Step.Lifetime > StartOf(draft.Steps.Count) + .00001f)
                note = T("消去の途中で攻撃が終了します", "The attack ends before the fade finishes.");
            Label(controls, note, 0, 50, 480, 32, 21).color = Gold;
            if (Step.FadeMode == FadeMode.Uniform)
            {
                Line(controls, 0, 14, 465);
                Label(controls, T("画像全体が徐々に透明になります", "The whole image fades to transparent."),
                    0, -39, 475, 50, 23);
                Hint(T("表示と消去の時間は補正タブと共通です", "Hold and fade times are shared with Style."));
                return;
            }

            Number(T("画像内角度（度）", "In image (°)"), 6, Step.FadeAngle, 5, 0, 360, v => Step.FadeAngle = v);
            var edge = new Color(Step.EdgeRed, Step.EdgeGreen, Step.EdgeBlue);
            Label(controls, T("境界色", "Edge color"), -177, -39, 130, 34, 21);
            Line(controls, -80, -39, 43, 30).color = edge;
            Label(controls, "#" + ColorUtility.ToHtmlStringRGB(edge), 10, -39, 128, 34, 22);
            Label(controls, T("0° 下   90° 右", "0° down   90° right"), 160, -39, 170, 34, 20);
            Number(T("赤", "Red"), -83, Step.EdgeRed, .05f, 0, 1, v => Step.EdgeRed = v);
            Number(T("緑", "Green"), -135, Step.EdgeGreen, .05f, 0, 1, v => Step.EdgeGreen = v);
            Number(T("青", "Blue"), -187, Step.EdgeBlue, .05f, 0, 1, v => Step.EdgeBlue = v);
            if (Step.FadeMode == FadeMode.Particles)
            {
                Number(T("粒の大きさ（%）", "Size (%)"), -239, Step.ParticleSize * 100, .5f, .5f, 20,
                    v => Step.ParticleSize = v / 100f);
                Number(T("粒の速さ（%/秒）", "Speed (%/s)"), -291, Step.ParticleSpeed * 100, 5, 0, 500,
                    v => Step.ParticleSpeed = v / 100f);
                Hint(T("画像の長辺が 100%   粒は消去と逆向きに流れます", "100% = long side   ·   Particles flow against the wipe"));
            }
            else
                Hint(T("画像の回転や反転に合わせて境界が進みます", "The edge turns and flips with the image."));
        }

        private void DrawSoundControls()
        {
            Button(controls, T("バニラから選択", "Vanilla sounds"), -79, 202, 321,
                () => Pick(T("バニラの効果音", "Vanilla sound effects"), SoundCatalog.Names, name => name,
                    name => { Step.Sound = name; Edited(); }, T("効果音名で検索    例   Slash", "Search sounds, e.g. Slash")));
            Button(controls, T("解除", "Clear"), 168, 202, 147, () => { Step.Sound = ""; Edited(); });
            Label(controls, Step.Sound.Length > 0 ? Step.Sound : T("効果音なし", "No sound"), 0, 135, 478, 60, 24).color = Gold;
            Line(controls, 0, 94, 470);
            Number(T("ピッチ下限", "Min pitch"), 44, Step.PitchMin, .05f, .1f, Step.PitchMax, v => Step.PitchMin = v);
            Number(T("ピッチ上限", "Max pitch"), -16, Step.PitchMax, .05f, Step.PitchMin, 3, v => Step.PitchMax = v);
            Label(controls, Step.PitchMin == Step.PitchMax
                ? T("固定ピッチ", "Fixed pitch") : T("手順の開始時に範囲内から抽選", "Random pitch at the start of the step"), 0, -82, 473, 46, 23);
            Button(controls, T("等倍に戻す", "Reset pitch"), 0, -150, 340, () => { Step.PitchMin = Step.PitchMax = 1; Edited(); });
            if (Step.Sound.Length > 0)
                Button(controls, T("試聴", "Listen"), 0, -232, 340, () =>
                {
                    playing = false;
                    preview.Silence();
                    status.text = preview.PlaySound(Step) ? Step.Sound : T("再生できませんでした", "Sound unavailable");
                    RefreshClock();
                    surface.Repaint = true;
                });
            Hint(T("下限と上限を同じ値にすると固定", "Set both pitches equal for a fixed pitch"));
        }

        private void AssignImage(string name)
        {
            Step.Image = name;
            draft.PruneImages();
            Edited();
        }
    }
}
