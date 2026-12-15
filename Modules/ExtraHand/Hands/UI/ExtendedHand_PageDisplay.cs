using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class ExtendedHand_PageDisplay : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<BattleUnitBottomStatUI, TextMeshProUGUI> HpText =
            typeof(BattleUnitBottomStatUI).FieldRefAccess<TextMeshProUGUI>("_txtHp");
        private readonly List<ExtendedHand_Tint> tints = new List<ExtendedHand_Tint>();
        private readonly Vector3[] corners = new Vector3[4];
        private ExtendedHand_PageVisual visual;
        private ExtendedHand_Definition hand;
        private BattleDiceCardModel page;
        private TextMeshProUGUI number;
        private int? lastNumber;

        private void Bind(BattleDiceCardUI view, ExtendedHand_Definition type)
        {
            if (visual == null) visual = new ExtendedHand_PageVisual(view);
            hand = type;
            page = view.CardModel;
            Draw();
        }

        private void Draw()
        {
            visual.Tint = hand.Tint;
            visual.Number = null;
            if (hand.ScriptType != null)
                ExtendedHand_Scripts.DrawPage(page.owner, hand.Id, page, visual);
            var slot = visual.Slot;
            if (tints.Count == 0 && visual.Tint != Color.white)
            {
                AddTint(slot.img_artwork);
                foreach (var image in slot.img_Frames) AddTint(image);
                foreach (var image in slot.img_linearDodges) AddTint(image);
            }
            foreach (var tint in tints) tint.SetFactor(visual.Tint);
            UpdateNumber(visual.Number);
        }

        private void AddTint(Image image)
        {
            if (image == null) return;
            var tint = image.GetComponent<ExtendedHand_Tint>();
            if (tint == null) tint = image.gameObject.AddComponent<ExtendedHand_Tint>();
            if (!tints.Contains(tint)) tints.Add(tint);
        }

        private void Clear()
        {
            hand = null;
            page = null;
            foreach (var tint in tints) tint.SetFactor(Color.white);
            if (number != null) number.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (hand?.ScriptType != null) Draw();
        }

        private void UpdateNumber(int? value)
        {
            if (!value.HasValue)
            {
                if (number != null) number.gameObject.SetActive(false);
                return;
            }
            var bottom = page.owner.view?.unitBottomStatUI;
            var hp = bottom == null ? null : HpText(bottom);
            if (hp == null)
            {
                if (number != null) number.gameObject.SetActive(false);
                return;
            }
            var slot = visual.Slot;
            if (number == null)
            {
                var area = new GameObject("BEP Extended Hand number", typeof(RectTransform));
                area.transform.SetParent(slot.transform, false);
                number = area.AddComponent<TextMeshProUGUI>();
                number.alignment = TextAlignmentOptions.Center;
                number.color = new Color(1f, .92f, .70f);
                number.enableWordWrapping = false;
                number.raycastTarget = false;
            }
            if (number.font != hp.font || number.fontSharedMaterial != hp.fontSharedMaterial)
            {
                number.font = hp.font;
                number.fontSharedMaterial = hp.fontSharedMaterial;
            }
            if (lastNumber != value)
            {
                number.text = value.Value.ToString(CultureInfo.InvariantCulture);
                lastNumber = value;
            }
            // Project the frame into the tilted card's up direction. The printed title
            // sits below the cost and range icon, especially in the collapsed hand.
            var title = slot.txt_cardName.rectTransform;
            title.GetWorldCorners(corners);
            var lower = slot.transform.InverseTransformPoint(corners[0]);
            var upper = slot.transform.InverseTransformPoint(corners[1]);
            var right = slot.transform.InverseTransformPoint(corners[2]);
            Vector3 up = (upper - lower).normalized;
            float height = Mathf.Max(1f, (upper - lower).magnitude);
            var origin = Vector3.Lerp(upper, right, .26f);
            float edge = Vector3.Dot(upper, up);
            Vector3 titleCenter = title.TransformPoint(title.rect.center);
            foreach (var frame in slot.img_Frames)
            {
                if (frame == null || !frame.isActiveAndEnabled) continue;
                // The separate ability panel also has a frame and unfolds higher
                // than the printed page on hover. Only measure the page itself.
                if (!frame.rectTransform.rect.Contains(frame.rectTransform.InverseTransformPoint(titleCenter))) continue;
                frame.rectTransform.GetWorldCorners(corners);
                foreach (var corner in corners)
                    edge = Mathf.Max(edge, Vector3.Dot(slot.transform.InverseTransformPoint(corner), up));
            }
            number.rectTransform.localPosition = origin + up * (edge - Vector3.Dot(origin, up) + height * .98f);
            number.rectTransform.rotation = title.rotation;
            number.rectTransform.sizeDelta = new Vector2(height * Mathf.Max(4f, number.text.Length * 1.4f), height * 2.4f);
            number.fontSize = height * 1.85f;
            number.gameObject.SetActive(true);
        }

        [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard))]
        private static class Patch_Bind
        {
            private static void Postfix(BattleDiceCardUI __instance)
            {
                var type = ExtendedHand_View.DisplayedType(__instance);
                var display = __instance.GetComponent<ExtendedHand_PageDisplay>();
                if (type == null)
                {
                    if (display != null) display.Clear();
                    return;
                }
                if (display == null) display = __instance.gameObject.AddComponent<ExtendedHand_PageDisplay>();
                display.Bind(__instance, type);
            }
        }

        [HarmonyPatch]
        private static class Patch_Release
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattleDiceCardUI), "OnDisable");
                yield return AccessTools.DeclaredMethod(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetEgoCardForPopup));
            }

            private static void Prefix(BattleDiceCardUI __instance) => __instance.GetComponent<ExtendedHand_PageDisplay>()?.Clear();
        }
    }
}
