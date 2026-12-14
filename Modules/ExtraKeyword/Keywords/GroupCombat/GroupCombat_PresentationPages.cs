using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class GroupCombat_PresentationPages : MonoBehaviour
    {
        private sealed class Slot
        {
            internal BattleDiceCardUI Page;
            internal GroupCombat_PresentationPortrait Portrait;
        }

        private static readonly AccessTools.FieldRef<BattleUnitInformationUI, BattleDiceCardUI> Preview =
            AccessTools.FieldRefAccess<BattleUnitInformationUI, BattleDiceCardUI>("previewCardUI");
        private readonly List<Slot> slots = new List<Slot>();
        private ScrollRect scroll;
        private RectTransform content;

        [HarmonyPatch(typeof(BattleUnitInformationUI), nameof(BattleUnitInformationUI.OpenUnitInformationByDice))]
        private static class Patch_Show
        {
            private static void Postfix(BattleUnitInformationUI __instance, BattleUnitModel unit, int diceidx)
            {
                var cards = unit?.cardSlotDetail?.cardAry;
                if (cards == null || diceidx < 0 || diceidx >= cards.Count) return;
                var action = cards[diceidx];
                if (GroupCombat_Ability.Count(action?.card) <= 0 ||
                    Singleton<StageController>.Instance.Phase != StageController.StagePhase.ApplyLibrarianCardPhase ||
                    !Singleton<StageController>.Instance.IsVisibleEnemyTarget()) return;

                var opponents = new List<BattlePlayingCardDataInUnitModel>();
                foreach (var sub in GroupCombat_Targets.GetTargets(action))
                {
                    var opponent = GroupCombat_Battle.GetClashPage(action, sub);
                    if (opponent != null) opponents.Add(opponent);
                }
                if (opponents.Count == 0) return;
                var display = __instance.GetComponent<GroupCombat_PresentationPages>() ??
                    __instance.gameObject.AddComponent<GroupCombat_PresentationPages>();
                display.Show(__instance, action, opponents);
            }
        }

        [HarmonyPatch(typeof(BattleUnitInformationUI), nameof(BattleUnitInformationUI.SetOpenData))]
        private static class Patch_Reset
        {
            private static void Prefix(BattleUnitInformationUI __instance)
            {
                var display = __instance.GetComponent<GroupCombat_PresentationPages>();
                if (display != null && display.scroll != null) display.scroll.gameObject.SetActive(false);
            }
        }

        private static RectTransform RectObject(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private void CreateList(RectTransform main)
        {
            var viewport = RectObject("Group Combat opposing pages", main.parent);
            viewport.pivot = new Vector2(0.5f, 1f);
            viewport.anchorMin = viewport.anchorMax = main.anchorMin;
            viewport.gameObject.AddComponent<RectMask2D>();
            var background = viewport.gameObject.AddComponent<Image>();
            background.color = Color.clear;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 80f;
            content = RectObject("Pages", viewport);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 1f);
            scroll.viewport = viewport;
            scroll.content = content;
        }

        private Slot CreateSlot(BattleDiceCardUI source)
        {
            var page = Instantiate(source, content);
            page.isProfileCard = true;
            var canvasGroup = page.GetComponent<CanvasGroup>() ?? page.gameObject.AddComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = canvasGroup.interactable = false;
            float side = ((RectTransform)page.transform).rect.height * 0.31f;
            var portrait = new GroupCombat_PresentationPortrait(page.transform, side);
            var corner = portrait.Root;
            corner.anchorMin = corner.anchorMax = corner.pivot = new Vector2(1f, 0f);
            corner.anchoredPosition = new Vector2(-14f, 14f);
            var slot = new Slot { Page = page, Portrait = portrait };
            slots.Add(slot);
            return slot;
        }

        private void Show(BattleUnitInformationUI panel, BattlePlayingCardDataInUnitModel action,
            List<BattlePlayingCardDataInUnitModel> opponents)
        {
            var source = Preview(panel);
            var main = (RectTransform)source.transform;
            if (scroll == null) CreateList(main);
            int columns = Mathf.Min(2, opponents.Count);
            float scale = columns == 1 ? 0.82f : 0.62f;
            float width = main.rect.width * main.localScale.x * scale;
            float height = main.rect.height * main.localScale.y * scale;
            const float gap = 6f;
            int rows = (opponents.Count + columns - 1) / columns;
            var viewport = scroll.viewport;
            // The main page's description can extend below the illustration.
            float bottom = main.rect.yMin;
            if (source.selfAbilityArea && source.selfAbilityArea.transform.parent.parent is RectTransform description)
                bottom -= description.rect.height * Mathf.Max(0, description.localScale.y - 1);
            viewport.anchoredPosition = main.anchoredPosition + new Vector2(0f, bottom * main.localScale.y - gap);
            float listWidth = columns * (width + gap) - gap;
            viewport.sizeDelta = new Vector2(listWidth, Mathf.Min(rows, 2) * (height + gap) - gap);
            content.sizeDelta = new Vector2(listWidth, rows * (height + gap) - gap);
            content.anchoredPosition = Vector2.zero;
            scroll.StopMovement();
            scroll.vertical = rows > 2;
            viewport.GetComponent<Image>().raycastTarget = scroll.vertical;

            for (int i = 0; i < opponents.Count; i++)
            {
                var opponent = opponents[i];
                var slot = i < slots.Count ? slots[i] : CreateSlot(source);
                var rect = (RectTransform)slot.Page.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.localScale = slot.Page.scaleOrigin = main.localScale * scale;
                rect.anchoredPosition = new Vector2(i % columns * (width + gap) + width * 0.5f,
                    -(i / columns * (height + gap) + height * 0.5f));
                slot.Page.gameObject.SetActive(true);
                // The native preview applies hidden abilities and disguised enemy pages.
                // Bind that preview to this slot for the duration of the call.
                Preview(panel) = slot.Page;
                try { panel.ShowPreviewCard(opponent.card, true); }
                finally { Preview(panel) = source; }
                slot.Page.SetPreviewResist(action.owner, action.card);
                slot.Portrait.Bind(opponent.owner);
            }
            for (int i = opponents.Count; i < slots.Count; i++) slots[i].Page.gameObject.SetActive(false);
            scroll.gameObject.SetActive(true);
        }
    }
}
