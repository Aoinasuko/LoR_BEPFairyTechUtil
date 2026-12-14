using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BEPFTU.Record
{
    // Paint the native Esc button artwork once, away from the game cameras.
    // Drawing the finished badge after copying the back buffer keeps it out of
    // both the recording and its thumbnail, even at the game's full frame rate.
    internal static class RecIndicator
    {
        internal static RenderTexture Create()
        {
            var panel = (UIEscPanel)SingletonBehavior<UIPopupWindowManager>.Instance.popupPanels[(int)UIPopupType.Esc];
            var template = panel.buttons[0];
            var font = template.GetComponentInChildren<TextMeshProUGUI>(true);
            var badge = new RenderTexture(256, 80, 24, RenderTextureFormat.ARGB32);
            var camera = new GameObject("BEPFTU.RecBadge").AddComponent<Camera>();
            var prior = RenderTexture.active;
            try
            {
                camera.enabled = false;
                camera.targetTexture = badge;
                camera.orthographic = true;
                camera.orthographicSize = badge.height / 2f;
                camera.aspect = (float)badge.width / badge.height;
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 20;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.useOcclusionCulling = false;
                camera.transform.position = new Vector3(4000, 4000, 4000);
                var board = Box(camera.transform);
                board.localPosition = new Vector3(0, 0, 10);
                var canvas = board.gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 |
                    AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
                foreach (var name in new[] { "[Image]Bg", "[Image]TitleFrame" })
                {
                    var source = template.transform.Find(name).GetComponent<Image>();
                    var image = Box(board).gameObject.AddComponent<Image>();
                    image.sprite = source.sprite;
                    image.type = source.type;
                    image.color = source.color;
                }
                var dot = Box(board).gameObject.AddComponent<RecDot>();
                dot.rectTransform.anchoredPosition = new Vector2(-61, 0);
                dot.color = new Color32(255, 78, 64, 255);
                var text = Box(board).gameObject.AddComponent<TextMeshProUGUI>();
                text.rectTransform.anchoredPosition = new Vector2(22, 0);
                text.font = font.font;
                text.fontSharedMaterial = font.fontSharedMaterial;
                text.fontSize = 52;
                text.alignment = TextAlignmentOptions.Center;
                text.color = new Color32(255, 94, 79, 255);
                text.text = "REC";
                Canvas.ForceUpdateCanvases();
                camera.Render();
                return badge;
            }
            catch
            {
                Object.Destroy(badge);
                throw;
            }
            finally
            {
                RenderTexture.active = prior;
                camera.targetTexture = null;
                Object.Destroy(camera.gameObject);
            }
        }

        private static RectTransform Box(Transform parent)
        {
            var box = (RectTransform)new GameObject("Badge", typeof(RectTransform)).transform;
            box.SetParent(parent, false);
            box.sizeDelta = new Vector2(256, 80);
            return box;
        }

        internal static void Draw(RenderTexture badge)
        {
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            var previous = RenderTexture.active;
            GL.PushMatrix();
            try
            {
                RenderTexture.active = null;
                GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
                Graphics.DrawTexture(new Rect(Screen.width - 306 * scale, 22 * scale, 145 * scale, 45 * scale), badge);
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = previous;
            }
        }
    }

    // Some localized LoR fonts substitute a hollow square for U+25CF.
    internal sealed class RecDot : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            mesh.AddVert(Vector3.zero, color, Vector2.zero);
            const int edges = 32;
            for (int i = 0; i <= edges; i++)
            {
                float angle = i * (2 * Mathf.PI / edges);
                mesh.AddVert(new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * 15, color, Vector2.zero);
                if (i > 0) mesh.AddTriangle(0, i + 1, i);
            }
        }
    }
}
