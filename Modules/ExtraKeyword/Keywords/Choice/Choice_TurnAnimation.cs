using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class Choice_TurnAnimation : MonoBehaviour
    {
        private const float Duration = 0.24f;
        private static readonly System.Reflection.FieldInfo VisualRoot =
            typeof(BattleDiceCardUI).Field("vibeRect");

        private BattleDiceCardUI view;
        private BattleDiceCardModel model;
        private Transform visual;
        private RectTransform hitArea;
        private Quaternion restRotation;
        private float started;
        private bool faceRevealed;
        private bool interrupted;

        internal bool IsTurning(BattleDiceCardModel card)
        {
            return isActiveAndEnabled && !interrupted && model == card;
        }

        internal void Begin(BattleDiceCardUI slot, RectTransform hit)
        {
            RestoreRotation();
            view = slot;
            model = slot.CardModel;
            visual = VisualRoot?.GetValue(slot) as Transform;
            if (visual == null)
            {
                RefreshFace();
                model = null;
                enabled = false;
                return;
            }

            restRotation = visual.localRotation;
            KeepHitArea(hit);
            started = Time.unscaledTime;
            faceRevealed = false;
            interrupted = false;
            enabled = true;
        }

        // Every native raycast target is under vibeRect. Retain the hovered graphic's
        // footprint while it turns edge-on so the hand does not hand hover to another card.
        private void KeepHitArea(RectTransform hit)
        {
            if (hit == null) return;
            if (hitArea == null)
            {
                var area = new GameObject("Page turn hit area", typeof(RectTransform), typeof(Image));
                hitArea = (RectTransform)area.transform;
                hitArea.SetParent(view.transform, false);
                area.layer = view.gameObject.layer;
                area.GetComponent<Image>().color = Color.clear;
            }
            var corners = new Vector3[4];
            hit.GetWorldCorners(corners);
            var first = view.transform.InverseTransformPoint(corners[0]);
            var bounds = new Bounds(first, Vector3.zero);
            for (int i = 1; i < corners.Length; i++)
                bounds.Encapsulate(view.transform.InverseTransformPoint(corners[i]));
            hitArea.sizeDelta = bounds.size;
            hitArea.localPosition = bounds.center;
            hitArea.gameObject.SetActive(true);
        }

        private void LateUpdate()
        {
            // Slots are pooled and may display a different page on the very next frame.
            if (view == null || view.CardModel != model || visual == null)
            {
                Finish();
                return;
            }

            float progress = interrupted ? 1f : Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - started) / Duration);
            if (!faceRevealed && progress >= 0.5f)
            {
                faceRevealed = true;
                RefreshFace();
            }
            if (progress >= 1f)
            {
                Finish();
                return;
            }

            float angle = progress * 180f - (faceRevealed ? 180f : 0f);
            visual.localRotation = restRotation * Quaternion.Euler(0f, angle, 0f);
        }

        private void RefreshFace()
        {
            view.SetCard(model);
            if (view.IsEntered)
                view.ShowDetail();
            else
                view.SetLinearDodgeColor(false);
        }

        private void Finish()
        {
            enabled = false;
            visual = null;
            model = null;
        }

        private void RestoreRotation()
        {
            if (visual != null)
                visual.localRotation = restRotation;
        }

        private void OnDisable()
        {
            interrupted = enabled;
            RestoreRotation();
            if (hitArea != null)
                hitArea.gameObject.SetActive(false);
        }
    }
}
