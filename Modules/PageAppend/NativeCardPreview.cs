using System;
using System.Collections.Generic;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BEPPageAppend
{
    internal static class NativeCardPreview
    {
        private static readonly AccessTools.FieldRef<UIOriginCardSlot, TextMeshProUGUI> NameField =
            typeof(UIOriginCardSlot).FieldRefAccess<TextMeshProUGUI>("txt_cardName");
        private static readonly AccessTools.FieldRef<UIDetailCardSlot, bool> OnKeyword =
            typeof(UIDetailCardSlot).FieldRefAccess<bool>("OnKeyword");
        private static readonly AccessTools.FieldRef<UIDetailCardSlot, List<UIDetailCardDescSlot>> EffectRows =
            typeof(UIDetailCardSlot).FieldRefAccess<List<UIDetailCardDescSlot>>("rightDescSlotList");
        private static readonly AccessTools.FieldRef<UIDetailCardSlot, TextMeshProUGUI> SelfText =
            typeof(UIDetailCardSlot).FieldRefAccess<TextMeshProUGUI>("txt_selfAbility");
        private static readonly AccessTools.FieldRef<UIDetailCardSlot, GameObject> SelfRow =
            typeof(UIDetailCardSlot).FieldRefAccess<GameObject>("ob_selfAbility");
        [ThreadStatic] private static DiceCardXmlInfo renderingDraft;

        internal static TextMeshProUGUI TitleOf(UIOriginCardSlot slot)
        {
            return NameField(slot);
        }

        internal static TextMeshProUGUI Show(RectTransform bounds, DiceCardXmlInfo card, TMP_FontAsset font, bool isDraft)
        {
            var previous = renderingDraft;
            renderingDraft = isDraft ? card : null;
            try { return Render(bounds, card, font); }
            finally { renderingDraft = previous; }
        }

        // Some detail renderers, including CustomRarityUtil's die text colors, resolve the
        // slot's ID again. The unfinished page exists only while this preview is being drawn.
        [HarmonyPatch(typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool))]
        private static class DraftLookup
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(LorId id, ref DiceCardXmlInfo __result)
            {
                if (renderingDraft != null && (__result == null || __result.isError) && id == renderingDraft.id)
                    __result = renderingDraft;
            }
        }

        private static TextMeshProUGUI Render(RectTransform bounds, DiceCardXmlInfo card, TMP_FontAsset font)
        {
            if (card == null) return null;
            // The librarian's card selection pop-up owns this particular two-panel prefab.
            var pagePanel = UI.UIController.Instance.GetUIPanel(UIPanelType.Page);
            var equipInfo = pagePanel.GetComponentInChildren<UICardEquipInfoPanel>(true);
            var template = equipInfo.GetComponentInChildren<UIDetailCardSlot>(true);
            var slot = Object.Instantiate(template, bounds, false);
            var root = (RectTransform)slot.transform;
            root.name = "CardDetail";
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;
            root.anchoredPosition = Vector2.zero;
            slot.gameObject.SetActive(true);
            slot.SetActiveSlot(true);
            OnKeyword(slot) = false;
            slot.SetData(new DiceCardItemModel(card));
            var name = TitleOf(slot);
            if (card.workshopID == Entry.PackageId) name.richText = false;
            foreach (var graphic in slot.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            foreach (var selectable in slot.GetComponentsInChildren<Selectable>(true)) selectable.enabled = false;

            // The slot's root is centered over the illustrated half. Fit the combined visual
            // bounds, including the right-hand rarity frame, rather than the prefab's root.
            var left = (RectTransform)root.Find("[Rect]Pivot/[Rect]LeftPanel/[Rect]NormalFrame");
            var right = (RectTransform)root.Find("[Rect]Pivot/[Rect]RightPanel/[Rect]Frame/[Image]BgFrame");
            var corners = new Vector3[4];
            var box = FrameBounds(root, left, corners);
            box.Encapsulate(FrameBounds(root, right, corners));
            bool scrollable = FitEffectRows(slot, card);
            float bottom = scrollable ? 32f : 0f;
            float scale = Mathf.Min((bounds.rect.width - 24f) / box.size.x, (bounds.rect.height - bottom - 24f) / box.size.y);
            root.localScale = new Vector3(scale, scale, 1);
            root.anchoredPosition = -new Vector2(box.center.x, box.center.y) * scale + Vector2.up * bottom * .5f;
            if (scrollable)
            {
                // The stock detail prefab can show its graphics while its root CanvasGroup
                // blocks pointer input. Only the new viewport and scrollbar have raycast targets.
                var input = slot.GetComponent<CanvasGroup>();
                if (input != null) input.Enable();
                var hint = Child(bounds, "ScrollHint").gameObject.AddComponent<TextMeshProUGUI>();
                hint.font = font;
                hint.text = L10n.Get("UiScrollEffects");
                hint.alignment = TextAlignmentOptions.Center;
                hint.color = new Color(.81f, .70f, .51f);
                hint.fontSize = 17;
                hint.raycastTarget = false;
                hint.rectTransform.anchorMin = new Vector2(0, 0);
                hint.rectTransform.anchorMax = new Vector2(1, 0);
                hint.rectTransform.pivot = new Vector2(.5f, 0);
                hint.rectTransform.anchoredPosition = Vector2.zero;
                hint.rectTransform.sizeDelta = new Vector2(0, 28);
            }
            return name;
        }

        private static Bounds FrameBounds(RectTransform root, RectTransform frame, Vector3[] corners)
        {
            frame.GetWorldCorners(corners);
            var box = new Bounds(root.InverseTransformPoint(corners[0]), Vector3.zero);
            for (int i = 1; i < corners.Length; i++) box.Encapsulate(root.InverseTransformPoint(corners[i]));
            return box;
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static bool FitEffectRows(UIDetailCardSlot slot, DiceCardXmlInfo card)
        {
            var rows = EffectRows(slot);
            var group = rows[0].transform.parent.GetComponent<VerticalLayoutGroup>();
            var list = (RectTransform)group.transform;
            var selfText = SelfText(slot);
            var selfRow = (RectTransform)SelfRow(slot).transform;
            // The stock frame fits five dice. Extra dice from mods use the very same native row.
            for (int i = rows.Count; i < card.DiceBehaviourList.Count; i++)
            {
                var extra = Object.Instantiate(rows[rows.Count - 1], list, false);
                extra.gameObject.SetActive(true);
                extra.SetBehaviourInfo(card.DiceBehaviourList[i], card.id, card.DiceBehaviourList);
                rows.Add(extra);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(list);
            float used = group.padding.vertical;
            int count = 0;
            if (selfRow.gameObject.activeSelf)
            {
                used += SizeRow(selfRow, selfText);
                count++;
            }
            for (int i = 0; i < card.DiceBehaviourList.Count; i++)
            {
                var row = rows[i];
                used += SizeRow((RectTransform)row.transform, row.txt_ability);
                count++;
            }
            used += Mathf.Max(0, count - 1) * group.spacing;
            group.childControlHeight = false;
            group.childForceExpandHeight = false;
            var parent = (RectTransform)list.parent;
            // The original list begins below the slanted frame title. Leave its top and
            // horizontal layout in place and stop at the lower inside edge of the frame.
            float height = Mathf.Min(list.rect.height, 119f);
            if (used <= height)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(list);
                return false;
            }
            var viewport = Child(parent, "EffectViewport");
            viewport.anchorMin = list.anchorMin;
            viewport.anchorMax = list.anchorMax;
            viewport.pivot = new Vector2(.5f, 1);
            viewport.anchoredPosition = list.anchoredPosition + Vector2.up * list.rect.height * (1 - list.pivot.y);
            viewport.sizeDelta = new Vector2(list.rect.width, height);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            list.SetParent(viewport, false);
            list.anchorMin = list.anchorMax = list.pivot = new Vector2(.5f, 1);
            list.anchoredPosition = Vector2.zero;
            list.sizeDelta = new Vector2(viewport.rect.width, used);
            group.childAlignment = TextAnchor.UpperCenter;
            LayoutRebuilder.ForceRebuildLayoutImmediate(list);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 13;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var track = Child(viewport, "Scrollbar");
            track.anchorMin = new Vector2(1, 0);
            track.anchorMax = Vector2.one;
            track.pivot = new Vector2(1, .5f);
            track.anchoredPosition = Vector2.zero;
            track.sizeDelta = new Vector2(2.5f, 0);
            track.gameObject.AddComponent<Image>().color = new Color(.12f, .10f, .08f, .9f);
            var thumb = Child(track, "Handle");
            thumb.anchorMin = Vector2.zero;
            thumb.anchorMax = Vector2.one;
            thumb.offsetMin = thumb.offsetMax = Vector2.zero;
            var handle = thumb.gameObject.AddComponent<Image>();
            handle.color = new Color(.75f, .58f, .32f);
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.targetGraphic = handle;
            scrollbar.handleRect = thumb;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalNormalizedPosition = 1;
            return true;
        }

        private static float SizeRow(RectTransform row, TextMeshProUGUI text)
        {
            var rect = text.rectTransform;
            float width = rect.rect.width;
            text.enableWordWrapping = true;
            // TMP's SetText can update the render buffer without updating the text getter.
            // Measuring a supplied string would overwrite colors applied to that buffer.
            float required = text.GetPreferredValues(width, Mathf.Infinity).y + 2;
            if (required <= row.rect.height) return row.rect.height;
            row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, required);
            // Preserve the prefab's alignment beside its die icon and value.
            var min = rect.anchorMin;
            var max = rect.anchorMax;
            min.y = 0;
            max.y = 1;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, 0);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 0);
            return required;
        }
    }
}
