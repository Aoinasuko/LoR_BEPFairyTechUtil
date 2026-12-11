using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BEPKeywordSet
{
    internal sealed class Incineration_Effect : MonoBehaviour
    {
        private const int Steps = 4096;
        internal const float Duration = 0.78f;
        private static readonly System.Random Variation = new System.Random();
        internal static bool IsQuitting { get; private set; }
        private Texture2D image;
        private GameObject screen;
        private Incineration_EffectSlot source;
        private Sound.SoundEffectPlayer sound;
        private Action finished;
        private Color32[] original, pixels;
        private ushort[] spread;
        private Incineration_Embers embers;
        private float startedAt;
        private int frame;

        static Incineration_Effect() => Application.quitting += () => IsQuitting = true;

        internal static bool TryPlay(BattleDiceCardUI view, Action finished)
        {
            if (IsQuitting || view == null || !view.isActiveAndEnabled || view.CardModel == null ||
                finished == null || Incineration_EffectSlot.IsHidden(view)) return false;
            var canvas = view.GetComponentInParent<Canvas>();
            if (canvas == null || !canvas.isActiveAndEnabled) return false;
            Texture2D snapshot = null;
            GameObject overlay = null;
            GameObject screen = null;
            try
            {
                Rect bounds = default;
                try { snapshot = Incineration_EffectCapture.Capture(view, out bounds); }
                catch (Exception ex) { Debug.LogWarning("[BEPKeywordSet] Could not capture all page layers: " + ex); }
                var colors = snapshot != null ? snapshot.GetPixels32() : null;
                if (colors == null || !Array.Exists(colors, color => color.a > 16))
                {
                    if (snapshot != null) Object.Destroy(snapshot);
                    snapshot = Incineration_EffectCapture.Artwork(view, out bounds);
                    colors = snapshot != null ? snapshot.GetPixels32() : null;
                }
                if (snapshot == null || !Array.Exists(colors, color => color.a > 16))
                {
                    if (snapshot != null) Object.Destroy(snapshot);
                    return false;
                }
                screen = new GameObject("B.E.P. paper overlay", typeof(RectTransform), typeof(Canvas));
                screen.layer = view.gameObject.layer;
                var layer = screen.GetComponent<Canvas>();
                layer.renderMode = RenderMode.ScreenSpaceOverlay;
                layer.sortingOrder = short.MaxValue;
                layer.targetDisplay = canvas.rootCanvas.targetDisplay;
                overlay = new GameObject("B.E.P. Incineration", typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(RawImage), typeof(Incineration_Effect));
                overlay.layer = screen.layer;
                var rect = (RectTransform)overlay.transform;
                rect.SetParent(screen.transform, false);
                PlaceOnScreen(view, canvas, bounds, rect);
                var graphic = overlay.GetComponent<RawImage>();
                graphic.raycastTarget = false;
                graphic.texture = snapshot;
                var burn = overlay.GetComponent<Incineration_Effect>();
                burn.screen = screen;
                var origin = bounds.center;
                if (view.img_artwork != null && view.img_artwork.isActiveAndEnabled)
                {
                    var art = view.img_artwork.rectTransform;
                    origin = view.transform.InverseTransformPoint(art.TransformPoint(art.rect.center));
                }
                burn.Initialize(snapshot, colors, Rect.PointToNormalized(bounds, origin));
                burn.source = Incineration_EffectSlot.Hide(view);
                burn.startedAt = Time.realtimeSinceStartup;
                burn.finished = finished;
                try { burn.sound = Keyword_EffectSound.Burn.Play(); }
                catch (Exception ex) { Debug.LogWarning("[BEPKeywordSet] Could not play Incineration: " + ex.Message); }
                return true;
            }
            catch (Exception ex)
            {
                if (overlay != null) Object.Destroy(overlay);
                if (screen != null) Object.Destroy(screen);
                if (snapshot != null) Object.Destroy(snapshot);
                Debug.LogWarning("[BEPKeywordSet] Could not render Incineration: " + ex);
                return false;
            }
        }

        internal static void PlaceOnScreen(BattleDiceCardUI view, Canvas canvas, Rect bounds, RectTransform rect,
            bool keepIgnitionVisible = true)
        {
            var root = canvas.rootCanvas;
            var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null :
                canvas.worldCamera ?? root.worldCamera ?? Camera.main;
            Vector2 Point(float x, float y) => RectTransformUtility.WorldToScreenPoint(camera,
                view.transform.TransformPoint(new Vector3(x, y)));
            var bottomLeft = Point(bounds.xMin, bounds.yMin);
            var bottomRight = Point(bounds.xMax, bounds.yMin);
            var topLeft = Point(bounds.xMin, bounds.yMax);
            var topRight = Point(bounds.xMax, bounds.yMax);
            var horizontal = (bottomRight - bottomLeft + topRight - topLeft) * 0.5f;
            var vertical = (topLeft - bottomLeft + topRight - bottomRight) * 0.5f;
            var center = (bottomLeft + bottomRight + topLeft + topRight) * 0.25f;
            var size = new Vector2(horizontal.magnitude, vertical.magnitude);
            // Idle hand cards can extend below the viewport. Keep the ignition point visible
            // while allowing the lower edge of the sheet to continue below the screen.
            if (keepIgnitionVisible)
            {
                float margin = Mathf.Min(size.y * 0.27f, Screen.height * 0.18f);
                center.y = Mathf.Clamp(center.y, margin, Screen.height - margin);
                center.x = Mathf.Clamp(center.x, 0, Screen.width);
            }
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = center;
            rect.sizeDelta = size;
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(horizontal.y, horizontal.x) * Mathf.Rad2Deg);
        }

        private void Initialize(Texture2D snapshot, Color32[] colors, Vector2 origin)
        {
            image = snapshot;
            original = colors;
            pixels = (Color32[])original.Clone();
            spread = new ushort[pixels.Length];
            int width = image.width, height = image.height;
            float unit = 1f / Mathf.Max(width, height);
            int seed = Variation.Next(1000);
            float cx = width * (origin.x + 0.04f * ((float)Variation.NextDouble() - 0.5f));
            float cy = height * (origin.y + 0.04f * ((float)Variation.NextDouble() - 0.5f));
            // Bake the continuous fire front on a coarse grid, then interpolate. Each
            // group of 36 pixels shares the three noise evaluations.
            const int cell = 6;
            int columns = (width - 1) / cell + 2;
            int rows = (height - 1) / cell + 2;
            var field = new float[rows * columns];
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < columns; col++)
                {
                    float dx = (col * cell - cx) * unit, dy = (row * cell - cy) * unit;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float grain = (Mathf.PerlinNoise(seed + dx * 10f, dy * 10f) - 0.5f) * 0.093f +
                        (Mathf.PerlinNoise(dx * 44f, seed + dy * 44f) - 0.5f) * 0.029f +
                        (Mathf.PerlinNoise(dx * 83f, seed + dy * 83f) - 0.5f) * 0.012f;
                    field[row * columns + col] = (radius + Mathf.Min(1f, radius * 14f) * grain) * Steps;
                }
            int last = 1;
            for (int y = 0, i = 0; y < height; y++)
            {
                int row = (y / cell) * columns;
                float v = (y % cell) / (float)cell;
                for (int x = 0; x < width; x++, i++)
                {
                    if (original[i].a == 0) continue;
                    int cellIndex = row + x / cell;
                    float u = (x % cell) / (float)cell;
                    float top = field[cellIndex] + u * (field[cellIndex + 1] - field[cellIndex]);
                    int bottomIndex = cellIndex + columns;
                    float bottom = field[bottomIndex] + u * (field[bottomIndex + 1] - field[bottomIndex]);
                    int grain = ((x * 53 ^ y * 31 ^ seed) & 7) - 3;
                    int arrival = Math.Max(0, (int)(top + v * (bottom - top)) + grain);
                    spread[i] = (ushort)arrival;
                    last = Math.Max(last, arrival);
                }
            }
            for (int i = 0; i < spread.Length; i++) spread[i] = (ushort)(spread[i] * Steps / last);
            var sparks = new GameObject("Flying embers", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Incineration_Embers));
            sparks.layer = gameObject.layer;
            var rect = (RectTransform)sparks.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            embers = sparks.GetComponent<Incineration_Embers>();
            embers.Prepare(seed, original, spread, width, height);
        }

        private void Update()
        {
            source?.CheckBinding();
            float elapsed = Time.realtimeSinceStartup - startedAt;
            if (elapsed >= Duration)
            {
                Complete(letSoundFinish: true);
                return;
            }
            int next = (int)(elapsed * 38f);
            if (next == frame || image == null) return;
            frame = next;
            float t = Mathf.Clamp01((elapsed - 0.035f) / (Duration - 0.065f));
            int front = (int)(Steps * t * (0.65f + 0.35f * t)) - 110 + (int)(t * 150);
            embers.Advance(elapsed, front);
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a == 0) continue;
                int gap = spread[i] - front;
                if (gap >= 160) continue;
                var paper = original[i];
                if (gap < -14) pixels[i] = default;
                else if (gap < 0) pixels[i] = new Color32(255, 115, 28, (byte)(paper.a * (gap + 14) / 14));
                else if (gap < 22) pixels[i] = Blend(255, 226, 135, 255, 126, 24, gap, 22, paper.a);
                else if (gap < 56) pixels[i] = Blend(255, 126, 24, 133, 37, 14, gap - 22, 34, paper.a);
                else if (gap < 85) pixels[i] = Blend(133, 37, 14, 37, 21, 17, gap - 56, 29, paper.a);
                else pixels[i] = Blend(37, 21, 17, paper.r, paper.g, paper.b, gap - 85, 75, paper.a);
            }
            image.SetPixels32(pixels);
            image.Apply(false);
        }

        private static Color32 Blend(int r, int g, int b, int toR, int toG, int toB, int n, int count, byte alpha) =>
            new Color32((byte)(r + (toR - r) * n / count), (byte)(g + (toG - g) * n / count),
                (byte)(b + (toB - b) * n / count), alpha);

        private void Complete(bool letSoundFinish = false)
        {
            var callback = finished;
            if (callback == null) return;
            finished = null;
            try
            {
                if (screen != null && screen.activeInHierarchy) screen.SetActive(false);
                source?.Release();
                if (!letSoundFinish && sound != null)
                {
                    if (sound.source != null) sound.source.Stop();
                    sound.ManualDestroy();
                }
            }
            finally
            {
                if (screen != null) Object.Destroy(screen);
                try { callback(); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }

        private void OnDisable() => Complete();

        private void OnDestroy()
        {
            Complete();
            if (image != null) Object.Destroy(image);
            if (screen != null) Object.Destroy(screen);
        }
    }
}
