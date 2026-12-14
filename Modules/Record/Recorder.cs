using System;
using System.Collections;
using System.IO;
using BEPFTU.Base;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using static BEPFTU.Record.RecordText;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PackageChecks")]

namespace BEPFTU.Record
{
    public sealed class RecordInitializer : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string owner = ModPaths.PackageId + ".Record";
            if (Harmony.HasAnyPatches(owner)) return;
            new Harmony(owner).PatchAll(typeof(RecordInitializer).Assembly);
            Application.quitting += Recorder.Discard;
        }
    }

    internal static class RecordText
    {
        internal static string T(string ja, string en) => TextDataModel.CurrentLanguage == "jp" ? ja : en;
    }

    internal static class Recorder
    {
        private static Capture capture;
        private static EncodingSession session;
        private static string notice;
        internal static bool IsSaved { get; private set; }
        internal static bool CanSave => !IsSaved && session != null && session.Complete &&
            !session.LowSpace && session.Error == null;
        internal static string Notice
        {
            get
            {
                if (session != null && session.LowSpace) return T("録画中断（空き容量100GB未満）", "Stopped (under 100 GB free)");
                if (session?.Error != null) return T("録画に失敗しました", "Recording failed");
                if (session != null && !session.Complete) return T("録画の準備中…", "Preparing recording…");
                return notice;
            }
        }

        internal static void Start()
        {
            if (session != null || notice != null) return;
            try
            {
                var store = new RecordingStore(RecordingStore.Root, DateTime.Now);
                var executable = Path.Combine(Path.GetDirectoryName(typeof(Recorder).Assembly.Location), "RecordEncoder.exe");
                float scale = Mathf.Min(1f, 1280f / Screen.width, 720f / Screen.height);
                int w = Mathf.Max(16, (int)(Screen.width * scale / 2) * 2);
                int h = Mathf.Max(16, (int)(Screen.height * scale / 2) * 2);
                int rate = AudioSettings.outputSampleRate;
                session = new EncodingSession(store, executable, w, h, rate == 44100 || rate == 48000 ? rate : 0);
                if (session.LowSpace) { Debug.LogWarning("[BEPFTU.Record] " + Notice); return; }
                capture = new GameObject("BEPFTU.Record").AddComponent<Capture>();
                UnityEngine.Object.DontDestroyOnLoad(capture.gameObject);
                capture.Begin(session, w, h);
                Debug.Log($"[BEPFTU.Record] Started {w}x{h}, audio {rate} Hz");
            }
            catch (Exception error) { Fail(error); }
        }

        internal static void Fail(Exception error)
        {
            Debug.LogWarning("[BEPFTU.Record] " + error);
            notice = T("録画に失敗しました", "Recording failed");
            StopCapture();
            session?.Discard();
            session = null;
        }

        private static void StopCapture()
        {
            if (capture)
            {
                try { capture.End(); }
                catch (Exception error) { Debug.LogWarning("[BEPFTU.Record] " + error); }
            }
            capture = null;
        }

        internal static void StopForResult()
        {
            StopCapture();
            session?.Finish();
        }

        internal static bool Save()
        {
            if (!CanSave) return false;
            try
            {
                session.Save();
                IsSaved = true;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BEPFTU.Record] " + e);
                notice = T("保存失敗・再試行", "Save failed · retry");
                return false;
            }
        }

        internal static void Discard()
        {
            StopCapture();
            session?.Discard();
            session = null;
            notice = null;
            IsSaved = false;
        }
    }

    internal sealed class Capture : MonoBehaviour
    {
        private EncodingSession session;
        private RenderTexture screen, output, badge;
        private GameAudio tap;
        private long due;
        private float checkListener;
        private AsyncGPUReadbackRequest lastRequest;
        private bool requested;

        internal void Begin(EncodingSession current, int width, int height)
        {
            session = current;
            AttachListener();
            output = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            badge = RecIndicator.Create();
            StartCoroutine(Frames());
        }

        private void AttachListener()
        {
            checkListener = Time.realtimeSinceStartup + 1;
            if (session.Audio == null) return;
            if (tap && tap.isActiveAndEnabled && tap.GetComponent<AudioListener>()?.enabled == true) return;
            if (tap) { tap.Buffer = null; Destroy(tap); }
            foreach (var listener in FindObjectsOfType<AudioListener>())
            {
                if (!listener.isActiveAndEnabled) continue;
                tap = listener.gameObject.AddComponent<GameAudio>();
                tap.Buffer = session.Audio;
                break;
            }
        }

        private IEnumerator Frames()
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (session != null)
            {
                yield return endOfFrame;
                try
                {
                    if (session.LowSpace) { End(); yield break; }
                    if (session.Error != null) { Recorder.Fail(session.Error); yield break; }
                    if (Time.realtimeSinceStartup >= checkListener) AttachListener();
                    long time = session.Clock.Elapsed.Ticks;
                    if (time >= due && Screen.width > 0 && Screen.height > 0)
                    {
                        long interval = TimeSpan.TicksPerSecond / EncodingSession.Fps;
                        due = Math.Max(due + interval, time + interval / 2);
                        CopyScreen(time);
                    }
                    if (time % TimeSpan.TicksPerSecond < 650 * TimeSpan.TicksPerMillisecond) RecIndicator.Draw(badge);
                }
                catch (Exception e) { Recorder.Fail(e); yield break; }
            }
        }

        private void CopyScreen(long time)
        {
            var pixels = session.Rent();
            if (pixels == null) return;
            if (!screen || screen.width != Screen.width || screen.height != Screen.height)
            {
                if (screen) Destroy(screen);
                screen = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            }
            var prior = RenderTexture.active;
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
                Graphics.Blit(screen, output);
            }
            finally { RenderTexture.active = prior; }

            var owner = session;
            lastRequest = AsyncGPUReadback.Request(output, 0, TextureFormat.BGRA32, request =>
            {
                if (owner != session) return;
                try
                {
                    if (request.hasError) throw new IOException("GPU readback failed");
                    request.GetData<byte>().CopyTo(pixels);
                    owner.Submit(pixels, time);
                }
                catch (Exception e) { owner.Error = e; }
            });
            requested = true;
        }

        internal void End()
        {
            StopAllCoroutines();
            if (tap) { tap.Buffer = null; Destroy(tap); }
            try
            {
                if (requested && !lastRequest.done) lastRequest.WaitForCompletion();
            }
            finally
            {
                session = null;
                if (badge) Destroy(badge);
                if (screen) Destroy(screen);
                if (output) Destroy(output);
                Destroy(gameObject);
            }
        }
    }
}
