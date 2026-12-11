using System.Collections.Generic;
using BattleCharacterProfile;
using HarmonyLib;
using LOR_BattleUnit_UI;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPRaidBattle
{
    // Update before the EventSystem so a click can reach the die on the first frame of retreat.
    [DefaultExecutionOrder(-1000)]
    internal sealed class RaidHealthBars : MonoBehaviour, ICanvasRaycastFilter
    {
        private BattleCharacterProfileUI[] rows;
        private RectTransform panel;
        private RectTransform parent;
        private Canvas canvas;
        private readonly Vector3[] corners = new Vector3[4];
        private bool measureContents = true;
        private Vector3 contentLeft;
        private SpeedDiceUI coveredDie;
        private Camera diceCamera;
        private float restingX;
        private float lastAppliedX;
        private float offset;
        private bool retracted;

        internal void Bind(BattleCharacterProfileUI[] profiles)
        {
            panel = (RectTransform)transform;
            parent = panel.parent as RectTransform;
            canvas = GetComponentInParent<Canvas>();
            rows = profiles;
            measureContents = true;
        }

        public bool IsRaycastLocationValid(Vector2 point, Camera eventCamera) => !retracted && offset == 0f;

        // A librarian's speech bubble can reach a die well to the left of the HP column.
        // Use the game's sorted hits to give that die the click, including on the frame
        // the pointer arrives. Other HUDs and unobstructed dialogue keep their input order.
        [HarmonyPatch(typeof(EventSystem), nameof(EventSystem.RaycastAll))]
        private static class DiceBehindProfiles
        {
            private static void Postfix(PointerEventData eventData, List<RaycastResult> raycastResults)
            {
                if (!RaidBattle.Active || UIControlManager.isControllerInput || raycastResults.Count < 2) return;
                var bars = raycastResults[0].gameObject.GetComponentInParent<RaidHealthBars>();
                if (bars == null || !bars.isActiveAndEnabled) return;
                int i = 1;
                while (i < raycastResults.Count && raycastResults[i].gameObject.transform.IsChildOf(bars.transform)) i++;
                if (i == raycastResults.Count) return;
                var hit = raycastResults[i];
                var die = hit.gameObject.GetComponentInParent<SpeedDiceUI>();
                if (die?.view?.model?.faction != Faction.Player) return;
                raycastResults.RemoveRange(0, i);
                if (eventData.position == (Vector2)Input.mousePosition)
                {
                    bars.coveredDie = die;
                    bars.diceCamera = hit.module.eventCamera;
                }
            }
        }

        private void Update()
        {
            if (rows == null || parent == null || canvas == null || !canvas.isActiveAndEnabled ||
                !RaidBattle.Active || !Input.mousePresent || UIControlManager.isControllerInput)
            {
                Restore();
                return;
            }

            var root = canvas.rootCanvas;
            var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            var viewport = root.pixelRect;
            Vector2 mouse = Input.mousePosition;
            if (!viewport.Contains(mouse) || !TryGetRestingBounds(camera, out var bounds))
            {
                Restore();
                return;
            }

            // Measure the original column even while it moves. A larger exit margin avoids
            // repeatedly opening and closing when the cursor rests on the trigger boundary.
            float margin = viewport.height / 1080f * (retracted ? 36f : 18f);
            if (coveredDie != null && (!coveredDie.isActiveAndEnabled ||
                !RectTransformUtility.RectangleContainsScreenPoint(coveredDie.rect, mouse, diceCamera)))
                coveredDie = null;
            bool nearBars = mouse.x >= bounds.xMin - margin && mouse.x <= bounds.xMax + margin &&
                            mouse.y >= bounds.yMin - margin && mouse.y <= bounds.yMax + margin;
            retracted = nearBars || coveredDie != null;
            if (!retracted && offset == 0f) return;

            // Include long speech bubbles in the travel distance, but only use the visible
            // profile column (or an actually obscured die) to decide when to retract it.
            if (measureContents)
            {
                contentLeft = RectTransformUtility.CalculateRelativeRectTransformBounds(panel, panel).min;
                measureContents = false;
            }
            var homeLeft = panel.TransformPoint(contentLeft) - parent.TransformVector(Vector3.right * offset);
            var left = RectTransformUtility.WorldToScreenPoint(camera, homeLeft);
            left.x = Mathf.Min(left.x, bounds.xMin);
            var right = new Vector2(viewport.xMax + Mathf.Max(8f, viewport.height / 90f), left.y);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, left, camera, out var start) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, right, camera, out var end))
            {
                Restore();
                return;
            }
            float travel = Mathf.Max(0f, end.x - start.x);
            SetOffset(Mathf.MoveTowards(offset, retracted ? travel : 0f, travel * Time.unscaledDeltaTime / 0.12f));
        }

        private bool TryGetRestingBounds(Camera camera, out Rect bounds)
        {
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            var displacement = parent.TransformVector(Vector3.right * offset);
            foreach (var row in rows)
            {
                if (row == null || !row.gameObject.activeInHierarchy) continue;
                ((RectTransform)row.transform).GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var screen = RectTransformUtility.WorldToScreenPoint(camera, corner - displacement);
                    min = Vector2.Min(min, screen);
                    max = Vector2.Max(max, screen);
                }
            }
            bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return min.x <= max.x;
        }

        private void SetOffset(float next)
        {
            if (panel != null && next != offset)
            {
                var anchor = panel.anchoredPosition;
                // Restore the original coordinate exactly, preserving any movement applied
                // by the game or another HUD mod during the slide.
                if (offset == 0f) restingX = anchor.x;
                else restingX += anchor.x - lastAppliedX;
                anchor.x = restingX + next;
                panel.anchoredPosition = anchor;
                lastAppliedX = panel.anchoredPosition.x;
            }
            offset = next;
        }

        private void Restore()
        {
            coveredDie = null;
            retracted = false;
            SetOffset(0f);
        }

        private void OnRectTransformDimensionsChange() => measureContents = true;
        private void OnDisable() => Restore();
    }
}
