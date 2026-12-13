using System;
using System.Runtime.InteropServices;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BEPFTU.DevAnimationEditer
{
    // The scene and its EventSystem stay in the game. Only the editor's LoR canvas
    // is painted into the second window, and only when its contents have changed.
    internal sealed class EditorSurface : IDisposable
    {
        internal const int Size = 960;
        private readonly Camera camera;
        private readonly RenderTexture target;
        private readonly Texture2D pixels;
        private readonly uint[] frame = new uint[Size * Size];
        internal readonly RectTransform Board;
        internal readonly EditorWindow Window;
        private EditorButton hovered, pressed;
        internal bool Repaint = true;

        internal EditorSurface()
        {
            try
            {
                Window = new EditorWindow(Size, Size);
                target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
                pixels = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                camera = new GameObject("Animation editor camera").AddComponent<Camera>();
                camera.enabled = false;
                camera.targetTexture = target;
                camera.orthographic = true;
                camera.orthographicSize = Size * .5f;
                camera.aspect = 1f;
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 20f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.032f, .028f, .026f);
                camera.useOcclusionCulling = false;
                camera.transform.position = new Vector3(4000, 4000, 4000);
                Board = AnimationEditor.Box(camera.transform, "Dice editor", 0, 0, Size, Size);
                Board.localPosition = new Vector3(0, 0, 10);
                var canvas = Board.gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 |
                    AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            Window?.Dispose();
            if (camera != null) { camera.targetTexture = null; Object.Destroy(camera.gameObject); }
            if (target != null) { target.Release(); Object.Destroy(target); }
            if (pixels != null) Object.Destroy(pixels);
        }

        internal void Paint()
        {
            if (!Repaint || Window.Closed) return;
            Repaint = false;
            var previous = RenderTexture.active;
            try
            {
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
                pixels.GetRawTextureData<uint>().CopyTo(frame);
            }
            finally { RenderTexture.active = previous; }

            // ReadPixels and a positive-height Win32 DIB both start at the bottom row.
            for (int i = 0; i < frame.Length; i++)
            {
                uint rgba = frame[i];
                frame[i] = (rgba & 0xff00ff00u) | ((rgba & 255u) << 16) | ((rgba >> 16) & 255u);
            }
            var pinned = GCHandle.Alloc(frame, GCHandleType.Pinned);
            try { Window.Present(pinned.AddrOfPinnedObject()); }
            finally { pinned.Free(); }
        }

        internal void Pointer(EditorInput input, RectTransform modal)
        {
            var world = Board.TransformPoint(new Vector3(input.X - Size / 2, Size / 2 - input.Y, 0));
            EditorButton over = null;
            var scope = modal != null ? modal : Board;
            foreach (var button in scope.GetComponentsInChildren<EditorButton>())
            {
                var rect = (RectTransform)button.transform;
                if (button.interactable && rect.rect.Contains(rect.InverseTransformPoint(world))) over = button;
            }
            if (hovered != over)
            {
                if (hovered) hovered.Highlight.SetActive(hovered.Active);
                if (over) over.Highlight.SetActive(true);
                hovered = over;
                Repaint = true;
            }
            if (input.Message == 0x201) pressed = over;
            if (input.Message == 0x202)
            {
                var down = pressed;
                pressed = null;
                if (over && down == over)
                {
                    Repaint = true;
                    over.onClick.Invoke();
                }
            }
        }
    }
}
