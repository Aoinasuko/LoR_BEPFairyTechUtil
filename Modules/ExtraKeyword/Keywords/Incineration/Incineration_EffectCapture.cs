using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BEPKeywordSet
{
    internal static class Incineration_EffectCapture
    {
        private static readonly MethodInfo Populate = AccessTools.DeclaredMethod(typeof(Graphic), "OnPopulateMesh",
            new[] { typeof(VertexHelper) });
        private static readonly int MainTexture = Shader.PropertyToID("_MainTex");

        // Snapshot the rendered layers instead of cloning the slot, which has live input,
        // animation and hand-management behaviours. The private camera sees no scene objects.
        internal static Texture2D Capture(BattleDiceCardUI view, out Rect rect)
        {
            rect = default;
            var ownedMeshes = new List<Mesh>();
            RenderTexture target = null;
            GameObject cameraObject = null;
            Texture2D snapshot = null;
            var previous = RenderTexture.active;
            try
            {
                using (var commands = new CommandBuffer { name = "B.E.P. page silhouette" })
                {
                    var graphics = view.GetComponentsInChildren<Graphic>();
                    // A hand being opened has no canvas depths yet. GetComponentsInChildren
                    // already follows the native sibling draw order; sorting a set of
                    // unidentified layers would put the black backplate over the artwork.
                    if (Array.TrueForAll(graphics, graphic => graphic.depth >= 0))
                        Array.Sort(graphics, (a, b) => a.depth.CompareTo(b.depth));
                    Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
                    Vector2 max = new Vector2(float.MinValue, float.MinValue);
                    var toPage = view.transform.worldToLocalMatrix;
                    var props = new MaterialPropertyBlock();
                    foreach (var graphic in graphics)
                    {
                        if (!graphic.isActiveAndEnabled || graphic.color.a <= 0.002f ||
                            graphic.canvasRenderer.cull || graphic.canvasRenderer.GetInheritedAlpha() <= 0.002f) continue;
                        if (view.KeywordListUI != null && graphic.transform.IsChildOf(view.KeywordListUI.transform)) continue;
                        // The hand prefab includes empty TMP submeshes without a source
                        // material. Reading their instanced material constructs Material(null).
                        Material material;
                        if (graphic is TMP_Text label) material = label.fontSharedMaterial;
                        else if (graphic is TMP_SubMeshUI glyphs) material = glyphs.sharedMaterial;
                        else material = graphic.material;
                        if (material == null) continue;
                        Mesh mesh;
                        try { mesh = GetMesh(graphic, ownedMeshes); }
                        catch (Exception) { continue; } // Uninitialised optional graphic on a modded hand.
                        if (mesh == null || mesh.vertexCount < 3 || mesh.subMeshCount == 0) continue;
                        var texture = graphic is TMP_Text || graphic is TMP_SubMeshUI
                            ? material.mainTexture : graphic.mainTexture;
                        if (texture == null) continue;
                        var matrix = toPage * graphic.transform.localToWorldMatrix;
                        var bounds = mesh.bounds;
                        var a = bounds.min;
                        var b = bounds.max;
                        Extend(matrix.MultiplyPoint3x4(a));
                        Extend(matrix.MultiplyPoint3x4(b));
                        Extend(matrix.MultiplyPoint3x4(new Vector3(a.x, b.y, a.z)));
                        Extend(matrix.MultiplyPoint3x4(new Vector3(b.x, a.y, b.z)));
                        props.Clear();
                        props.SetTexture(MainTexture, texture);
                        commands.DrawMesh(mesh, matrix, material, 0, 0, props);
                    }
                    if (max.x <= min.x || max.y <= min.y) return null;
                    rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                    // A bounded snapshot keeps a full-screen hand zoom and small screens inexpensive.
                    float scale = 448f / Mathf.Max(rect.width, rect.height);
                    int width = Mathf.Max(2, Mathf.RoundToInt(rect.width * scale));
                    int height = Mathf.Max(2, Mathf.RoundToInt(rect.height * scale));
                    target = RenderTexture.GetTemporary(width, height, 16, RenderTextureFormat.ARGB32);
                    cameraObject = new GameObject("B.E.P. page capture", typeof(Camera));
                    var camera = cameraObject.GetComponent<Camera>();
                    camera.enabled = false;
                    camera.cullingMask = 0;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = Color.clear;
                    camera.orthographic = true;
                    camera.orthographicSize = rect.height * 0.5f;
                    camera.aspect = rect.width / rect.height;
                    camera.nearClipPlane = 0.01f;
                    camera.farClipPlane = 2000f;
                    camera.transform.position = new Vector3(rect.center.x, rect.center.y, -1000f);
                    camera.targetTexture = target;
                    camera.AddCommandBuffer(CameraEvent.AfterEverything, commands);
                    camera.Render();
                    camera.RemoveCommandBuffer(CameraEvent.AfterEverything, commands);
                    camera.targetTexture = null;
                    RenderTexture.active = target;
                    snapshot = new Texture2D(width, height, TextureFormat.RGBA32, false) {
                        name = "B.E.P. burning page", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
                    };
                    snapshot.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    snapshot.Apply(false);
                    return snapshot;

                    void Extend(Vector2 p)
                    {
                        min = Vector2.Min(min, p);
                        max = Vector2.Max(max, p);
                    }
                }
            }
            catch
            {
                if (snapshot != null) Object.Destroy(snapshot);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                if (cameraObject != null) Object.Destroy(cameraObject);
                if (target != null) RenderTexture.ReleaseTemporary(target);
                foreach (var mesh in ownedMeshes) Object.Destroy(mesh);
            }
        }

        // A modded renderer may use a Graphic which cannot rebuild its mesh outside its
        // normal canvas pass. Preserve the actual card illustration in that case.
        internal static Texture2D Artwork(BattleDiceCardUI view, out Rect rect)
        {
            rect = default;
            var image = view.img_artwork;
            var sprite = image == null ? null : image.overrideSprite ?? image.sprite;
            if (sprite == null || sprite.texture == null) return null;
            var corners = new Vector3[4];
            image.rectTransform.GetWorldCorners(corners);
            Vector2 low = view.transform.InverseTransformPoint(corners[0]), high = low;
            foreach (var point in corners)
            {
                Vector2 p = view.transform.InverseTransformPoint(point);
                low = Vector2.Min(low, p);
                high = Vector2.Max(high, p);
            }
            rect = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
            if (rect.width <= 0 || rect.height <= 0) return null;
            var uvMin = Vector2.one;
            var uvMax = Vector2.zero;
            foreach (var uv in sprite.uv)
            {
                uvMin = Vector2.Min(uvMin, uv);
                uvMax = Vector2.Max(uvMax, uv);
            }
            float scale = 448f / Mathf.Max(rect.width, rect.height);
            int width = Mathf.Max(2, Mathf.RoundToInt(rect.width * scale));
            int height = Mathf.Max(2, Mathf.RoundToInt(rect.height * scale));
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(sprite.texture, target, uvMax - uvMin, uvMin);
                RenderTexture.active = target;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                texture.Apply(false);
                return texture;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static Mesh GetMesh(Graphic graphic, List<Mesh> owned)
        {
            if (graphic is TMP_Text text)
            {
                if (string.IsNullOrEmpty(text.text)) return null;
                if (text.havePropertiesChanged || text.mesh == null) text.ForceMeshUpdate();
                return text.mesh;
            }
            if (graphic is TMP_SubMeshUI sub) return sub.mesh;
            using (var vertices = new VertexHelper())
            {
                Populate.Invoke(graphic, new object[] { vertices });
                if (vertices.currentVertCount < 3) return null;
                var mesh = new Mesh();
                owned.Add(mesh);
                vertices.FillMesh(mesh);
                return mesh;
            }
        }
    }
}
