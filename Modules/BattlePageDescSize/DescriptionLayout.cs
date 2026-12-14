using System;
using System.Collections.Generic;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.BattlePageDescSize
{
    // A shop, inscription or Group Combat slot can be cloned from an expanded
    // page. Unity copies the native RectTransform values into the clone, so keep
    // its original dimensions on that same child as well.
    internal sealed class OriginalRect : MonoBehaviour
    {
        [SerializeField] private Vector2 pivot, position, size;
        [SerializeField] private Vector3 scale;
        [SerializeField] private bool changed;

        internal static void Remember(RectTransform rect)
        {
            var state = rect.GetComponent<OriginalRect>() ?? rect.gameObject.AddComponent<OriginalRect>();
            if (state.changed) return;
            state.pivot = rect.pivot;
            state.position = rect.anchoredPosition;
            state.size = rect.sizeDelta;
            state.scale = rect.localScale;
            state.changed = true;
        }

        internal void Restore()
        {
            if (!changed) return;
            var rect = (RectTransform)transform;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            rect.localScale = scale;
            changed = false;
        }
    }

    internal static class DescriptionLayout
    {
        internal static void Restore(Component page)
        {
            foreach (var state in page.GetComponentsInChildren<OriginalRect>(true)) state.Restore();
        }

        internal static void Library(UIOriginCardSlot page, GameObject ability, TextMeshProUGUI self,
            List<UIDetailCardDescSlot> dice, KeywordListUI keywords, float scale)
        {
            if (scale <= 1 || !self || dice == null) return;
            var list = ability.transform.parent as RectTransform;
            if (!list || !list.parent) return;
            var panel = list.parent.parent as RectTransform;
            if (!panel || !list.GetComponent<VerticalLayoutGroup>()) return;
            OriginalRect.Remember(panel);
            // The left-hand frame overlaps the first part of the right-hand frame.
            panel.anchoredPosition += Vector2.right * (38f * (scale - 1));
            panel.localScale = new Vector3(scale, scale, 1);
            // The rarity highlight is stored with the illustration but outlines
            // the description. Match its offset from the centre of the frame.
            var edge = panel.parent.Find("[Rect]LeftPanel/[Rect]NormalFrame/[Image]EdgeLinearDodge") as RectTransform;
            if (edge)
            {
                OriginalRect.Remember(edge);
                edge.anchoredPosition += new Vector2(46, -10) * (scale - 1);
                edge.localScale = panel.localScale;
            }
            // The equip dialog has a fixed column left of the list of librarians.
            // Fit both halves there and keep the close button below them clear.
            if (page.GetComponentInParent<UICardEquipInfoPanel>())
            {
                var pivot = (RectTransform)panel.parent;
                OriginalRect.Remember(pivot);
                float fit = 2f / (1 + scale);
                pivot.localScale *= fit;
                pivot.anchoredPosition += new Vector2(-55, 70) * (1 - fit);
            }
            MoveKeywords(keywords, 90f * (scale - 1));
            var texts = new List<TextMeshProUGUI>(dice.Count + 1);
            if (ability.activeSelf) texts.Add(self);
            foreach (var die in dice)
                if (die && die.gameObject.activeSelf && die.txt_ability) texts.Add(die.txt_ability);
            Reflow(list, texts, self, scale, false);
        }

        internal static void Battle(BattleDiceCardUI page, bool popup, float scale)
        {
            if (!page.txt_selfAbility || page.ui_behaviourDescList == null) return;
            var list = page.selfAbilityArea.transform.parent as RectTransform;
            if (!list || !list.GetComponent<VerticalLayoutGroup>()) return;
            var panel = list.parent as RectTransform;
            if (!panel || (page.isProfileCard && page.GetComponentInParent<ScrollRect>())) return;
            if (page.isProfileCard) PositionProfile(page, panel.rect.width, scale);
            if (scale <= 1) return;
            OriginalRect.Remember(panel);
            // The right half is stretch-anchored. Keep its seam at the illustration,
            // and grow up from the hand or down from the profile's top edge.
            panel.pivot = new Vector2(0, page.isProfileCard ? 1 : popup ? .5f : 0);
            panel.localScale = new Vector3(scale, scale, 1);
            // The hand animation draws a second corner over the old lower edge.
            // The enlarged panel already carries the full rarity frame.
            if (!page.isProfileCard && !popup)
            {
                var corner = panel.parent.Find("[Rect]LeftArea_Root/[Rect]LeftNormalFrame/[Image]RightBottom_Frame") as RectTransform;
                if (corner)
                {
                    OriginalRect.Remember(corner);
                    corner.localScale = Vector3.zero;
                }
            }
            MoveKeywords(page.KeywordListUI, panel.rect.width * (scale - 1));
            var texts = new List<TextMeshProUGUI>(page.ui_behaviourDescList.Count + 1);
            if (page.selfAbilityArea.activeSelf) texts.Add(page.txt_selfAbility);
            foreach (var die in page.ui_behaviourDescList)
                if (die && die.gameObject.activeSelf && die.txt_ability) texts.Add(die.txt_ability);
            Reflow(list, texts, page.txt_selfAbility, scale, true);
        }

        private static void PositionProfile(BattleDiceCardUI page, float width, float scale)
        {
            // The two profiles share the space between the resistance icons.
            // Leave a gap for both close buttons even at the largest setting.
            var slider = page.GetComponentInParent<BattleCardPreviewSlider>();
            if (!slider) return;
            var rect = (RectTransform)slider.transform;
            var button = rect.Find("[Image]Icon") as RectTransform;
            rect.GetComponent<OriginalRect>()?.Restore();
            if (button) button.GetComponent<OriginalRect>()?.Restore();
            if (rect.rect.width <= 0 || scale <= 1) return;
            OriginalRect.Remember(rect);
            float half = width * page.transform.localScale.x;
            float fit = Mathf.Min(1, 2.58f / (1 + scale));
            bool right = rect.localScale.x < 0;
            float shift = right ? scale * fit - 1 - .13f * (scale - 1) : 1 - fit + .22f * (scale - 1);
            // The slide animation owns anchoredPosition, including while hidden.
            rect.localScale *= fit;
            rect.pivot += Vector2.right * (half * shift / (rect.rect.width * fit));
            if (!right && button)
            {
                OriginalRect.Remember(button);
                button.anchoredPosition += Vector2.right * (half * (scale - 1));
            }
        }

        private static void MoveKeywords(KeywordListUI keywords, float offset)
        {
            if (!keywords) return;
            var rect = (RectTransform)keywords.transform;
            OriginalRect.Remember(rect);
            rect.anchoredPosition += Vector2.right * offset;
        }

        private static void Reflow(RectTransform list, List<TextMeshProUGUI> texts, TextMeshProUGUI self,
            float scale, bool battle)
        {
            if (texts.Count == 0) return;
            var group = list.GetComponent<VerticalLayoutGroup>();
            OriginalRect.Remember(list);
            // Preserve the upper left of the native list, including the angled
            // title on library pages. Battle coordinates are ten times larger.
            var topLeft = new Vector2(0, 1);
            list.anchoredPosition += Vector2.Scale(topLeft - list.pivot, list.rect.size);
            list.pivot = topLeft;
            float unit = battle ? 10 : 1;
            float width = battle ? 810 : 85;
            float height = battle ? 1300 : 119;
            float gaps = group.padding.vertical + group.spacing * (texts.Count - 1);
            float minimum = 22 * unit;
            float[] heights = new float[texts.Count];
            foreach (var text in texts)
            {
                OriginalRect.Remember((RectTransform)text.transform.parent);
                OriginalRect.Remember(text.rectTransform);
            }

            // Use the extra space for both larger type and more characters per
            // line. For dense pages, favour wrapping over enlarging the icons.
            float space = Mathf.Max(Mathf.Sqrt(scale), (gaps + minimum * texts.Count) / height);
            for (int pass = 0; pass < 2; pass++)
            {
                float total = gaps;
                for (int i = 0; i < texts.Count; i++)
                {
                    var text = texts[i];
                    float left = text == self ? 6 * unit : 35 * unit;
                    // Inactive hand slots still cache the previous TMP margin width.
                    float available = width * space - left - text.margin.x - text.margin.z;
                    float preferred = text.GetPreferredValues(available, Mathf.Infinity).y;
                    heights[i] = Mathf.Max(minimum, preferred + unit);
                    total += heights[i];
                }
                if (pass > 0 || total <= height * space || space >= scale) break;
                space = Mathf.Min(total / height, scale);
            }
            list.localScale = new Vector3(1 / space, 1 / space, 1);
            FitRows(heights, minimum, height * space - gaps);
            for (int i = 0; i < texts.Count; i++)
            {
                var text = texts[i].rectTransform;
                var row = (RectTransform)text.parent;
                row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, heights[i]);
                float left = texts[i] == self ? 6 * unit : 35 * unit;
                SetTextBox(text, left, width * space - left, heights[i]);
            }
            if (list.gameObject.activeInHierarchy) LayoutRebuilder.ForceRebuildLayoutImmediate(list);
        }

        private static void SetTextBox(RectTransform text, float left, float width, float height)
        {
            var row = (RectTransform)text.parent;
            text.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            text.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            text.anchoredPosition = new Vector2(left + (width - row.rect.width) * .5f, 0);
        }

        // Reserve space for each die before sharing the balance in proportion
        // to the measured extra lines. TMP auto-sizing handles any final overflow.
        internal static void FitRows(float[] heights, float minimum, float available)
        {
            float extra = 0;
            foreach (float height in heights) extra += height - minimum;
            float budget = Math.Max(0, available - minimum * heights.Length);
            if (extra <= budget) return;
            for (int i = 0; i < heights.Length; i++)
                heights[i] = minimum + (heights[i] - minimum) * (budget / extra);
        }
    }
}
