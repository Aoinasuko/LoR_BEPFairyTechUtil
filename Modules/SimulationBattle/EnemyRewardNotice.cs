using System.Collections.Generic;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.SimulationBattle
{
    internal sealed class EnemyRewardNotice : MonoBehaviour
    {
        private const float Slide = 0.28f, Hold = 3f;
        private static EnemyRewardNotice current;
        private readonly Queue<string> pending = new Queue<string>();
        private readonly Vector3[] corners = new Vector3[4];
        private SparringStage stage;
        private RectTransform panel, viewport, leftTeam, leftTeamFrame;
        private Transform leftStart;
        private BattleEmotionBar[] leftBars;
        private TextMeshProUGUI caption;
        private float started;
        private bool showing;

        internal static void Show(string pageName)
        {
            // Reward resolution must continue even if another mod replaces the native HUD.
            try { Enqueue(pageName); }
            catch (System.Exception error) { ReportFailure(error); }
        }

        private static void ReportFailure(System.Exception error)
        {
            Debug.LogWarning("[BEPFTU.SimulationBattle] Could not display the enemy reward notice: " + error);
            Clear();
        }

        private static void Enqueue(string pageName)
        {
            if (!Reception.Active || string.IsNullOrEmpty(pageName)) return;
            if (current != null && current.stage != Reception.Stage) Clear();
            if (current == null)
            {
                var host = new GameObject("EnemyRewardNotice", typeof(RectTransform), typeof(CanvasGroup));
                current = host.AddComponent<EnemyRewardNotice>();
                current.panel = host.GetComponent<RectTransform>();
                current.stage = Reception.Stage;
                var group = host.GetComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;
            }
            current.pending.Enqueue(TextDataModel.CurrentLanguage == "jp"
                ? "相手が" + pageName + "を取得しました"
                : "The opponent acquired " + pageName + ".");
        }

        internal static void Clear()
        {
            if (current == null) return;
            var host = current;
            current = null;
            host.pending.Clear();
            host.gameObject.SetActive(false);
            Destroy(host.gameObject);
        }

        private bool Bind()
        {
            var hud = SingletonBehavior<BattleManagerUI>.Instance;
            var bar = hud != null ? hud.ui_emotionInfoBar : null;
            if (bar == null) return false;
            var barCanvas = bar.GetComponentInParent<Canvas>();
            if (barCanvas == null) return false;
            var canvas = barCanvas.rootCanvas;
            viewport = (RectTransform)canvas.transform;
            panel.SetParent(viewport, false);
            gameObject.layer = barCanvas.gameObject.layer;
            panel.anchorMin = panel.anchorMax = new Vector2(0f, 1f);
            panel.pivot = new Vector2(0f, 1f);

            // These serialized slots stay on the physical left, even when stage direction
            // swaps the factions assigned to them in BattleEmotionInfoManagerUI.InitTeam.
            leftBars = Field<BattleEmotionBar[]>(bar, "enemyBars");
            var team = Field<BattleEmotionBarTeamSlotUI>(bar, "_enemyTEam");
            if (team != null)
            {
                leftTeam = team.GetComponent<RectTransform>();
                var frame = Field<Image>(team, "_frame");
                leftTeamFrame = frame != null ? frame.rectTransform : leftTeam;
            }
            var ends = Field<Transform[]>(bar, "left_lv1_fromTo");
            if (ends != null && ends.Length != 0) leftStart = ends[0];

            var layer = gameObject.AddComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingLayerID = barCanvas.sortingLayerID;
            var choiceCanvas = hud.ui_levelup != null ? hud.ui_levelup.GetComponent<Canvas>() : null;
            layer.sortingOrder = Mathf.Min(32767, 1 + Mathf.Max(barCanvas.sortingOrder,
                choiceCanvas != null ? choiceCanvas.sortingOrder : barCanvas.sortingOrder));

            var tooltip = bar.tooltipui;
            var drop = Field<BookDropTypo>(bar, "_droppedBookUI");
            var background = Field<Image>(tooltip, "img_bg");
            var border = Field<Image>(tooltip, "img_frame");
            if (background != null) AddArt("Background", background);
            if (border == null && drop != null && drop.frame != null) border = drop.frame.GetComponent<Image>();
            if (border != null) AddArt("Frame", border);
            var style = Field<TextMeshProUGUI>(tooltip, "txt_content");
            if (style == null && drop != null) style = drop.bookText;
            var text = Stretch("PageName");
            caption = text.gameObject.AddComponent<TextMeshProUGUI>();
            // TMP's Awake installs a default 200×50 sizeDelta, even on a stretched rect.
            // Reset it after component creation so the first glyph stays inside the frame.
            caption.autoSizeTextContainer = false;
            text.offsetMin = text.offsetMax = Vector2.zero;
            if (style != null)
            {
                caption.font = style.font;
                caption.fontSharedMaterial = style.fontSharedMaterial;
                caption.color = style.color;
            }
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.enableWordWrapping = true;
            caption.richText = false;
            caption.raycastTarget = false;
            return true;
        }

        private static T Field<T>(Component component, string name) where T : class =>
            component == null ? null : component.GetType().Field(name)?.GetValue(component) as T;

        private RectTransform Stretch(string name)
        {
            var child = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            child.SetParent(panel, false);
            child.gameObject.layer = gameObject.layer;
            child.anchorMin = Vector2.zero;
            child.anchorMax = Vector2.one;
            child.offsetMin = child.offsetMax = Vector2.zero;
            return child;
        }

        private void AddArt(string name, Image original)
        {
            var image = Stretch(name).gameObject.AddComponent<Image>();
            image.sprite = original.overrideSprite;
            image.type = original.type;
            image.pixelsPerUnitMultiplier = original.pixelsPerUnitMultiplier;
            image.color = original.color;
            image.material = original.material;
            image.raycastTarget = false;
        }

        private void LateUpdate()
        {
            try { UpdateNotice(); }
            catch (System.Exception error) { ReportFailure(error); }
        }

        private void UpdateNotice()
        {
            if (!Reception.Active || stage != Reception.Stage) { Clear(); return; }
            if (caption == null && !Bind()) return;
            if (!showing)
            {
                if (pending.Count == 0) { Clear(); return; }
                caption.text = pending.Dequeue();
                showing = true;
                started = Time.unscaledTime;
                Resize();
                caption.ForceMeshUpdate();
                // Japanese fallback glyphs can create new TMP graphics for this page.
                foreach (var submesh in caption.GetComponentsInChildren<TMP_SubMeshUI>(true))
                    submesh.raycastTarget = false;
            }
            float elapsed = Time.unscaledTime - started;
            float amount = elapsed < Slide ? elapsed / Slide : 1f - Mathf.Clamp01((elapsed - Slide - Hold) / Slide);
            Position(Mathf.SmoothStep(0f, 1f, amount));
            if (elapsed >= 2f * Slide + Hold) showing = false;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (viewport != null && caption != null && showing) Resize();
        }

        private void Resize()
        {
            float scale = Mathf.Min(viewport.rect.width / 1920f, viewport.rect.height / 1080f);
            if (scale <= 0f) return;
            caption.fontSize = 26f * scale;
            float inset = 18f * scale;
            caption.margin = new Vector4(inset, 0f, inset, 0f);
            float width = Mathf.Clamp(caption.GetPreferredValues(caption.text, 100000f, 100000f).x + 2f * inset,
                300f * scale, Mathf.Min(760f * scale, viewport.rect.width * 0.9f));
            float height = caption.GetPreferredValues(caption.text, width - 2f * inset, 100000f).y + 18f * scale;
            var size = new Vector2(width, Mathf.Max(50f * scale, height));
            if (panel.sizeDelta != size) panel.sizeDelta = size;
        }

        private float Bottom(RectTransform rect)
        {
            rect.GetWorldCorners(corners);
            float y = float.PositiveInfinity;
            for (int i = 0; i < corners.Length; i++)
                y = Mathf.Min(y, viewport.InverseTransformPoint(corners[i]).y);
            return y;
        }

        private void Position(float progress)
        {
            var bounds = viewport.rect;
            float scale = Mathf.Min(bounds.width / 1920f, bounds.height / 1080f);
            float bottom = float.PositiveInfinity;
            if (leftBars != null)
                foreach (var bar in leftBars)
                    if (bar != null) bottom = Mathf.Min(bottom, Bottom((RectTransform)bar.transform));
            if (leftTeamFrame != null && leftTeam != null && leftStart != null)
            {
                // The crest moves with emotion coins. Measure its lower edge at the fixed
                // start of the gauge so the notice stays still while the crest animates.
                float crest = Bottom(leftTeamFrame) + viewport.InverseTransformPoint(leftStart.position).y -
                    viewport.InverseTransformPoint(leftTeam.position).y;
                bottom = Mathf.Min(bottom, crest);
            }
            if (float.IsInfinity(bottom)) bottom = bounds.yMax - 145f * scale;
            float top = Mathf.Clamp(bottom - 8f * scale, bounds.yMin + panel.rect.height, bounds.yMax);
            float x = Mathf.Lerp(-panel.rect.width - 4f * scale, bounds.width * 0.005f, progress);
            panel.anchoredPosition = new Vector2(x, top - bounds.yMax);
        }
    }
}
