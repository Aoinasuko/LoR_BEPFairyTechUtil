using System;
using System.Globalization;
using System.IO;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;
using static BEPFTU.Record.RecordText;

namespace BEPFTU.Record
{
    internal sealed partial class GalleryWindow
    {
        private RawImage screen;
        private VideoPlayer player;
        private SeekBar timeline;
        private Button play, step, capture;
        private TextMeshProUGUI playLabel, clock, message, status;
        private bool ended, seeking;
        private float deadline;
        private int displayedSecond;

        private void BuildPlayer()
        {
            Skin(board, PanelFrame, 650, 150, 1076, 614);
            var viewport = Box(board, "Screen", 660, 160, 1056, 594);
            viewport.gameObject.AddComponent<Image>().color = Color.black;
            screen = Box(viewport, "Video", 0, 0, 1056, 594).gameObject.AddComponent<RawImage>();
            screen.raycastTarget = false;
            screen.enabled = false;
            message = Label(viewport, "", 30, 230, 996, 130, 32);

            var bar = Box(board, "Seek", 661, 786, 1054, 36);
            bar.gameObject.AddComponent<Image>().color = Color.clear;
            var track = Box(bar, "Track", 0, 13, 1054, 10);
            track.gameObject.AddComponent<Image>().color = new Color32(64, 49, 28, 255);
            var fill = Skin(track, Rule, 0, 0, 0, 0);
            fill.color = Gold;
            var handle = Box(bar, "Handle", 0, 0, 14, 0).gameObject.AddComponent<Image>();
            handle.rectTransform.pivot = new Vector2(.5f, .5f);
            handle.color = Gold;
            timeline = bar.gameObject.AddComponent<SeekBar>();
            timeline.fillRect = fill.rectTransform;
            timeline.handleRect = handle.rectTransform;
            timeline.targetGraphic = handle;
            timeline.onValueChanged.AddListener(Seek);
            play = ActionButton(board, T("再生", "Play"), 655, 849, 164, 60, TogglePlayback);
            playLabel = play.GetComponentInChildren<TextMeshProUGUI>();
            step = ActionButton(board, T("コマ送り", "Next frame"), 829, 849, 181, 60, () =>
            {
                player.Pause();
                player.StepForward();
            });
            clock = Label(board, "", 1020, 849, 301, 60, 26);
            capture = ActionButton(board, T("スクリーンショットを保存", "Save screenshot"), 1330, 849, 390, 60, Capture);
            status = Label(board, "", 650, 919, 1076, 83, 23);
            status.enableWordWrapping = true;
            status.color = Gold;
            SetControls(false);
        }

        private void LoadVideo(string path)
        {
            UnloadVideo();
            displayedSecond = -1;
            status.text = clock.text = "";
            message.text = T("読み込み中…", "Loading…");
            try
            {
                player = new GameObject("Playback").AddComponent<VideoPlayer>();
                player.transform.SetParent(transform, false);
                player.playOnAwake = false;
                player.source = VideoSource.Url;
                player.url = path;
                player.renderMode = VideoRenderMode.APIOnly;
                player.audioOutputMode = VideoAudioOutputMode.Direct;
                // The native Esc modal sets Time.timeScale to zero.
                player.timeReference = VideoTimeReference.Freerun;
                if (player.canSetTimeSource) player.timeSource = VideoTimeSource.AudioDSPTimeSource;
                player.waitForFirstFrame = true;
                player.errorReceived += PlaybackError;
                player.seekCompleted += source => { if (source == player) seeking = false; };
                player.loopPointReached += source =>
                {
                    if (source != player) return;
                    ended = true;
                    source.Pause();
                };
                deadline = Time.realtimeSinceStartup + 20;
                player.Play();
            }
            catch (Exception error) { PlaybackError(player, error.Message); }
        }

        private void PlaybackError(VideoPlayer source, string error)
        {
            if (source != player) return;
            Debug.LogWarning("[BEPFTU.Record] " + error);
            UnloadVideo();
            message.text = T("録画を再生できません。", "Could not play this recording.");
        }

        private void UnloadVideo()
        {
            if (!player) return;
            var old = player;
            player = null;
            old.errorReceived -= PlaybackError;
            old.Stop();
            Destroy(old.gameObject);
            screen.texture = null;
            screen.enabled = ended = seeking = false;
            timeline.SetValueWithoutNotify(0);
            SetControls(false);
        }

        private void SetControls(bool ready)
        {
            play.interactable = capture.interactable = ready;
            step.interactable = ready && player.canStep && !ended;
            timeline.interactable = ready && player.canSetTime;
            playLabel.text = ready && player.isPlaying ? T("一時停止", "Pause") : T("再生", "Play");
        }

        private void LateUpdate()
        {
            if (!UI.UIController.Instance || UI.UIController.Instance.CurrentUIPhase != UIPhase.Sephirah)
            {
                Close();
                return;
            }
            if (!player) return;
            if (!ended && (seeking || !player.isPrepared || !player.texture || player.frame < 0))
            {
                if (Time.realtimeSinceStartup > deadline) PlaybackError(player, "Video decoding timed out.");
                return;
            }
            if (!screen.enabled)
            {
                // Cue the first decoded frame before enabling capture, even for a paused clip.
                if (player.width == 0 || player.height == 0 || !(player.length > 0 && player.length < int.MaxValue))
                {
                    PlaybackError(player, "Invalid recording dimensions or duration.");
                    return;
                }
                player.Pause();
                float scale = Mathf.Min(1056f / player.width, 594f / player.height);
                var rect = screen.rectTransform;
                rect.pivot = rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(player.width, player.height) * scale;
                screen.enabled = true;
                message.text = "";
                timeline.maxValue = (float)player.length;
            }
            deadline = Time.realtimeSinceStartup + 20;
            if (player.texture) screen.texture = player.texture;
            SetControls(true);
            if (!timeline.Dragging) timeline.SetValueWithoutNotify(ended ? timeline.maxValue : (float)player.time);
            int second = (int)timeline.value;
            if (second == displayedSecond) return;
            displayedSecond = second;
            clock.text = Stamp(second) + " / " + Stamp((int)timeline.maxValue);
        }

        private static string Stamp(int seconds) => $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";

        private void Seek(float seconds)
        {
            if (!player || timeline.Dragging || !timeline.interactable) return;
            player.Pause();
            ended = false;
            double target = Math.Min(seconds, Math.Max(0, player.length - 1 / Math.Max(1, player.frameRate)));
            if (Math.Abs(player.time - target) < .001) return;
            seeking = true;
            SetControls(false);
            deadline = Time.realtimeSinceStartup + 20;
            player.time = target;
        }

        private void TogglePlayback()
        {
            if (player.isPlaying) player.Pause();
            else
            {
                if (ended && player.canSetTime) player.time = 0;
                ended = false;
                player.Play();
            }
        }

        private void Capture()
        {
            player.Pause();
            var source = screen.texture;
            var previousTarget = RenderTexture.active;
            RenderTexture target = null;
            Texture2D pixels = null;
            try
            {
                // Export the original frame, independent of the UI scale and any overlays.
                target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                pixels = new Texture2D(source.width, source.height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                var folder = Directory.CreateDirectory(Path.Combine(RecordingStore.Root, "Screenshots"));
                string name = Path.GetFileNameWithoutExtension(selected) + "_" +
                    DateTime.Now.ToString(RecordingStore.NameFormat, CultureInfo.InvariantCulture) + ".png";
                string path = Path.Combine(folder.FullName, name);
                File.WriteAllBytes(path, pixels.EncodeToPNG());
                status.text = T("スクリーンショットを保存しました。", "Screenshot saved.") + "\n" + path;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[BEPFTU.Record] " + error);
                status.text = T("スクリーンショットを保存できません。", "Could not save the screenshot.");
            }
            finally
            {
                RenderTexture.active = previousTarget;
                if (target) RenderTexture.ReleaseTemporary(target);
                if (pixels) Destroy(pixels);
            }
        }
    }

    // Let the user scrub the clock without queuing a decoder seek for every mouse move.
    internal sealed class SeekBar : Slider
    {
        internal bool Dragging { get; private set; }

        public override void OnPointerDown(PointerEventData data)
        {
            Dragging = IsInteractable() && data.button == PointerEventData.InputButton.Left;
            base.OnPointerDown(data);
        }

        public override void OnPointerUp(PointerEventData data)
        {
            base.OnPointerUp(data);
            if (!Dragging) return;
            Dragging = false;
            onValueChanged.Invoke(value);
        }
    }
}
