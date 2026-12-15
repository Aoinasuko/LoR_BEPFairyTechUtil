using System.Collections.Generic;
using System.Reflection;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.CustomReceptionLine
{
    internal sealed partial class Story_Invitation
    {
        private static readonly AccessTools.FieldRef<UIStoryProgressPanel, RectTransform> SizeRect =
            typeof(UIStoryProgressPanel).FieldRefAccess<RectTransform>("sizeRect");
        private static readonly AccessTools.FieldRef<UIStoryProgressPanel, RectTransform> PositionRect =
            typeof(UIStoryProgressPanel).FieldRefAccess<RectTransform>("posRect");
        private static readonly AccessTools.FieldRef<UIStoryProgressPanel, RectTransform> Viewport =
            typeof(UIStoryProgressPanel).FieldRefAccess<RectTransform>("rect_viewPort");
        private static readonly AccessTools.FieldRef<UIStoryProgressPanel, ScrollRect> MapScroll =
            typeof(UIStoryProgressPanel).FieldRefAccess<ScrollRect>("scroll_viewPort");
        private static readonly AccessTools.FieldRef<UIStoryProgressPanel, float> Sensitivity =
            typeof(UIStoryProgressPanel).FieldRefAccess<float>("sensitivity");
        private static readonly AccessTools.FieldRef<UIStoryProgressPanel, bool> Moving =
            typeof(UIStoryProgressPanel).FieldRefAccess<bool>("isRunningMove");
        private static readonly AccessTools.FieldRef<UIStoryProgressPanel, bool> Scaling =
            typeof(UIStoryProgressPanel).FieldRefAccess<bool>("isRunningScale");
        private static readonly MethodInfo MoveToIcon = typeof(UIStoryProgressPanel).Method("MoveIconTarget",
            new[] { typeof(Vector2), typeof(bool) });

        private readonly Dictionary<RectTransform, RectTransform> mapRects = new Dictionary<RectTransform, RectTransform>();
        private UIStoryProgressPanel storyCamera;
        private Story_ScrollRect storyScroll;
        private ScrollRect originalScroll;
        private RectTransform originalPosition, originalSize, storyPhase;
        private TextMeshProUGUI chapterCaption;
        private float originalCaptionWidth;
        private Vector2 savedMapPosition;
        private Vector3 savedMapScale;
        private bool savedMapView, savedMapInertia;

        private void BuildStoryMap()
        {
            var original = panel.InvCenterStoryPanel;
            originalScroll = MapScroll(original);
            originalPosition = PositionRect(original);
            originalSize = SizeRect(original);
            var sourceViewport = Viewport(original);
            mapRects.Clear();
            var viewport = MapRect(sourceViewport);
            CopyMapImage(sourceViewport.GetComponent<Image>(), viewport).raycastTarget = true;
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = sourceViewport.GetComponent<Mask>().showMaskGraphic;
            var size = MapRect(originalSize);
            var position = MapRect(originalPosition);
            storyScroll = MapRect((RectTransform)originalScroll.transform).gameObject.AddComponent<Story_ScrollRect>();
            storyScroll.viewport = originalScroll.viewport == null ? viewport : MapRect(originalScroll.viewport);
            storyScroll.content = MapRect(originalScroll.content);
            storyScroll.horizontal = originalScroll.horizontal;
            storyScroll.vertical = originalScroll.vertical;
            storyScroll.movementType = originalScroll.movementType;
            storyScroll.elasticity = originalScroll.elasticity;
            storyScroll.decelerationRate = originalScroll.decelerationRate;
            storyScroll.scrollSensitivity = originalScroll.scrollSensitivity;

            // Only the navigation methods use these fields. This instance has its own camera
            // transforms and never initializes the game's list of receptions or its filters.
            storyCamera = MapRect((RectTransform)original.transform).gameObject.AddComponent<UIStoryProgressPanel>();
            SizeRect(storyCamera) = size;
            PositionRect(storyCamera) = position;
            Viewport(storyCamera) = viewport;
            MapScroll(storyCamera) = storyScroll;
            Sensitivity(storyCamera) = Sensitivity(original);
            storyScroll.Setup(storyCamera, () => transition == null && CanUseRoute(),
                () => StopMapMotion(storyCamera, storyScroll));
            BuildStageDismissArea(viewport);
            stageDismiss.SetAsFirstSibling();

            var axis = MapRect((RectTransform)chapterTitle.parent);
            storyPhase = (RectTransform)axis.parent;
            var stem = chapterTitle.parent.Find("[Image]Line").GetComponent<Image>();
            CopyMapImage(stem, MapRect(stem.rectTransform));
            var title = MapRect(chapterTitle);
            var band = chapterTitle.Find("[Image]Bg").GetComponent<Image>();
            CopyMapImage(band, MapRect(band.rectTransform));
            chapterCaption = Instantiate(band.GetComponentInChildren<TextMeshProUGUI>(true), MapRect(band.rectTransform), false);
            originalCaptionWidth = chapterCaption.rectTransform.rect.width;
            SetStoryText(chapterCaption, line.Title);
            chapterCaption.enableWordWrapping = false;
            chapterCaption.enableAutoSizing = true;

            var crest = chapterTitle.Find("[Rect]Close (1)/[Rect]Icon/[Image]BookIcon").GetComponent<Image>();
            var emblem = CopyMapImage(crest, MapRect(crest.rectTransform));
            emblem.sprite = line.Emblem ?? crest.sprite;
            emblem.color = Color.white;
            BuildChapterSwitch(title, "ReturnToInvitation", () => Switch(false));
            BuildStages(axis);
        }

        private void FitChapterCaption()
        {
            // Keep the original left edge. The full-width English name otherwise
            // runs behind the invitation when the map zooms in on the first reception.
            var rect = chapterCaption.rectTransform;
            float width = Mathf.Min(Mathf.Ceil(chapterCaption.GetPreferredValues(chapterCaption.text).x), originalCaptionWidth * 1.35f);
            float extra = width - rect.rect.width;
            if (extra <= 0) return;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            rect.anchoredPosition += Vector2.right * (rect.pivot.x * extra);
        }

        // Match the real viewport, zoom pivot, scroll content and chapter origin under the
        // same invitation canvas. Different resolutions and open side panels affect these rects.
        private RectTransform MapRect(RectTransform source)
        {
            if (source == transform) return route;
            if (mapRects.TryGetValue(source, out var copy)) return copy;
            var parent = MapRect((RectTransform)source.parent);
            copy = Box(parent, source.name, 0f, 0f, 0f, 0f);
            CopyMapRect(source, copy);
            mapRects.Add(source, copy);
            return copy;
        }

        private static void CopyMapRect(RectTransform source, RectTransform copy)
        {
            copy.anchorMin = source.anchorMin;
            copy.anchorMax = source.anchorMax;
            copy.pivot = source.pivot;
            copy.sizeDelta = source.sizeDelta;
            copy.anchoredPosition3D = source.anchoredPosition3D;
            copy.localRotation = source.localRotation;
            copy.localScale = source.localScale;
        }

        private static Image CopyMapImage(Image source, RectTransform copy)
        {
            var image = copy.gameObject.AddComponent<Image>();
            image.sprite = source.sprite;
            image.type = source.type;
            image.color = source.color;
            image.material = source.material;
            image.fillCenter = source.fillCenter;
            image.preserveAspect = source.preserveAspect;
            image.raycastTarget = false;
            return image;
        }

        private void EnterStoryMap()
        {
            if (savedMapView) return;
            savedMapPosition = originalPosition.anchoredPosition;
            savedMapScale = originalSize.localScale;
            // A native centering animation temporarily disables inertia and normally
            // re-enables it when it finishes. Preserve a stationary map's own setting.
            savedMapInertia = originalScroll.inertia || Moving(panel.InvCenterStoryPanel);
            savedMapView = true;
            StopMapMotion(panel.InvCenterStoryPanel, originalScroll);
            StopMapMotion(storyCamera, storyScroll);
            foreach (var pair in mapRects) CopyMapRect(pair.Key, pair.Value);
        }

        private void LeaveStoryMap()
        {
            if (!savedMapView) return;
            savedMapView = false;
            StopMapMotion(storyCamera, storyScroll);
            originalSize.localScale = savedMapScale;
            originalPosition.anchoredPosition = savedMapPosition;
            originalScroll.inertia = savedMapInertia;
            ReleaseStoryNodeFocus();
        }

        private static void StopMapMotion(UIStoryProgressPanel camera, ScrollRect scroll)
        {
            camera.StopAllCoroutines();
            Moving(camera) = false;
            Scaling(camera) = false;
            scroll.StopMovement();
            scroll.inertia = true;
        }

        private void FocusStoryNode(RectTransform node)
        {
            if (!storyCamera.isActiveAndEnabled) return;
            storyScroll.StopMovement();
            Vector2 worldPosition = storyPhase.InverseTransformPoint(node.position);
            MoveToIcon.Invoke(storyCamera, new object[] { worldPosition, false });
        }

        private void BindStoryMapGestures(GameObject target)
        {
            var input = target.GetComponent<Story_MapGestures>();
            if (input == null) input = target.AddComponent<Story_MapGestures>();
            input.Setup(storyScroll);
        }
    }
}
