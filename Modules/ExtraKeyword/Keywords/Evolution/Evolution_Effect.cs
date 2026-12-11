using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BEPKeywordSet
{
    internal sealed class Evolution_Effect : MonoBehaviour
    {
        internal const float Duration = 0.82f;
        private const float RevealAt = 0.38f;
        private BattleUnitCardsInHandUI hand;
        private BattleDiceCardUI view;
        private BattleUnitModel owner;
        private BattleDiceCardModel target;
        private LorId targetFace;
        private Canvas nativeCanvas;
        private GameObject screen;
        private GameObject originalDetails;
        private RectTransform sheet;
        private RawImage paper, light;
        private Texture2D snapshot, silhouette;
        private Evolution_EffectLights motes;
        private Sound.SoundEffectPlayer sound;
        private Incineration_EffectSlot hidden;
        private Rect bounds;
        private float start;

        internal static bool IsOnScreen(BattleDiceCardUI slot)
        {
            var canvas = slot.GetComponentInParent<Canvas>();
            if (canvas == null || !canvas.isActiveAndEnabled || !canvas.rootCanvas.isActiveAndEnabled ||
                slot.img_artwork == null || !slot.img_artwork.isActiveAndEnabled ||
                slot.img_artwork.canvasRenderer.cull || slot.img_artwork.canvasRenderer.GetInheritedAlpha() < 0.02f) return false;
            var eye = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null :
                canvas.worldCamera ?? canvas.rootCanvas.worldCamera ?? Camera.main;
            var art = slot.img_artwork.rectTransform;
            var pixel = RectTransformUtility.WorldToScreenPoint(eye, art.TransformPoint(art.rect.center));
            return pixel.x >= 0 && pixel.y >= 0 && pixel.x <= Screen.width && pixel.y <= Screen.height;
        }

        internal static void Play(BattleUnitCardsInHandUI hand, BattleDiceCardUI slot, BattleUnitModel owner,
            BattleDiceCardModel target, BattleDiceCardModel original)
        {
            var effect = slot.GetComponent<Evolution_Effect>() ?? slot.gameObject.AddComponent<Evolution_Effect>();
            effect.Finish();
            try { effect.Begin(hand, slot, owner, target, original); }
            catch (Exception ex)
            {
                effect.Finish();
                Debug.LogWarning("[BEPKeywordSet] Could not show Evolution: " + ex);
            }
        }

        private void Begin(BattleUnitCardsInHandUI sourceHand, BattleDiceCardUI slot, BattleUnitModel librarian,
            BattleDiceCardModel evolved, BattleDiceCardModel original)
        {
            // Ask the actual hand renderer for the old print. The original is never put
            // back in the hand. Restore the real model before control returns to the game.
            Vector2 origin;
            Color32[] colors;
            Evolution_EffectPrint oldPrint;
            try
            {
                slot.SetCard(original);
                try { snapshot = Incineration_EffectCapture.Capture(slot, out bounds); }
                catch (Exception ex) { Debug.LogWarning("[BEPKeywordSet] Evolution card layers: " + ex.Message); }
                colors = snapshot != null ? snapshot.GetPixels32() : null;
                if (colors == null || !Array.Exists(colors, p => p.a > 16))
                {
                    if (snapshot != null) Object.Destroy(snapshot);
                    snapshot = Incineration_EffectCapture.Artwork(slot, out bounds);
                    colors = snapshot != null ? snapshot.GetPixels32() : null;
                }
                if (colors == null) return;
                var art = slot.img_artwork.rectTransform;
                origin = Rect.PointToNormalized(bounds, slot.transform.InverseTransformPoint(art.TransformPoint(art.rect.center)));
                oldPrint = new Evolution_EffectPrint(slot, bounds);
            }
            finally
            {
                slot.SetCard(evolved);
                if (slot.IsEntered) slot.ShowDetail();
            }

            for (int i = 0; i < colors.Length; i++)
                colors[i] = new Color32(255, 255, 255, colors[i].a);
            silhouette = new Texture2D(snapshot.width, snapshot.height, TextureFormat.RGBA32, false) {
                name = "Evolution light", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            silhouette.SetPixels32(colors);
            silhouette.Apply(false, true);

            hand = sourceHand;
            view = slot;
            owner = librarian;
            target = evolved;
            targetFace = evolved.GetID();
            nativeCanvas = slot.GetComponentInParent<Canvas>();
            screen = new GameObject("B.E.P. Evolution", typeof(RectTransform), typeof(Canvas));
            var canvas = screen.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            canvas.targetDisplay = nativeCanvas.rootCanvas.targetDisplay;
            var sheetObject = new GameObject("Previous page", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            sheet = (RectTransform)sheetObject.transform;
            sheet.SetParent(screen.transform, false);
            paper = sheetObject.GetComponent<RawImage>();
            paper.raycastTarget = false;
            paper.texture = snapshot;
            originalDetails = oldPrint.Draw(sheet);
            light = Layer<RawImage>("White silhouette");
            light.raycastTarget = false;
            light.texture = silhouette;
            light.color = Color.clear;
            motes = Layer<Evolution_EffectLights>("Light particles");
            motes.Setup(origin);
            Incineration_Effect.PlaceOnScreen(view, nativeCanvas, bounds, sheet, false);
            hidden = Incineration_EffectSlot.Hide(slot);
            start = Time.unscaledTime;
            enabled = true;
            try { sound = Keyword_EffectSound.Evolution.Play(); }
            catch (Exception ex) { Debug.LogWarning("[BEPKeywordSet] Evolution sound: " + ex.Message); }
        }

        private T Layer<T>(string name) where T : MaskableGraphic
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
            var area = (RectTransform)item.transform;
            area.SetParent(sheet, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = area.offsetMax = Vector2.zero;
            return item.GetComponent<T>();
        }

        private void LateUpdate()
        {
            if (target == null || view == null || !ReferenceEquals(view.CardModel, target) || target.GetID() != targetFace ||
                !Evolution_Presentation.IsHandVisible(hand, owner) || nativeCanvas == null ||
                !nativeCanvas.isActiveAndEnabled || !nativeCanvas.rootCanvas.isActiveAndEnabled)
            {
                Finish();
                return;
            }
            float time = Time.unscaledTime - start;
            if (time >= Duration) { Finish(letSoundFinish: true); return; }
            Incineration_Effect.PlaceOnScreen(view, nativeCanvas, bounds, sheet, false);
            if (time >= RevealAt && hidden != null)
            {
                paper.enabled = false;
                originalDetails.SetActive(false);
                hidden.Release();
                hidden = null;
            }
            float white = time < RevealAt ? Mathf.SmoothStep(0, 1, (time - 0.15f) / (RevealAt - 0.16f)) :
                1f - Mathf.SmoothStep(0, 1, (time - RevealAt) / 0.28f);
            light.color = new Color(1f, 0.99f, 0.94f, white);
            motes.At(time);
        }

        internal static void FinishOn(BattleDiceCardUI slot)
        {
            if (slot == null) return;
            var effect = slot.GetComponent<Evolution_Effect>();
            if (effect != null && effect.target != null) effect.Finish();
        }

        [HarmonyLib.HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard))]
        private static class Patch_Rebind
        {
            [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.First)]
            private static void Prefix(BattleDiceCardUI __instance, BattleDiceCardModel cardModel)
            {
                var effect = __instance.GetComponent<Evolution_Effect>();
                if (effect != null && effect.target != null && !ReferenceEquals(cardModel, effect.target)) effect.Finish();
            }
        }

        private void Finish(bool letSoundFinish = false)
        {
            target = null;
            if (screen != null)
            {
                screen.SetActive(false);
                Object.Destroy(screen);
                screen = null;
            }
            hidden?.Release();
            hidden = null;
            if (!letSoundFinish && sound != null)
            {
                if (sound.source != null) sound.source.Stop();
                sound.ManualDestroy();
            }
            sound = null;
            if (snapshot != null) Object.Destroy(snapshot);
            if (silhouette != null) Object.Destroy(silhouette);
            snapshot = silhouette = null;
            enabled = false;
        }

        private void OnDisable() { if (target != null) Finish(); }
    }
}
