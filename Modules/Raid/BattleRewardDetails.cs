using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPRaidBattle
{
    internal sealed class BattleRewardDetails : MonoBehaviour
    {
        private static readonly List<BattleRewardDetails> views = new List<BattleRewardDetails>();
        private BattleUnitInformationUI panel;
        private BattleUnitModel unit;
        private List<BattleEmotionCardModel> allCards;
        private Button next;
        private TextMeshProUGUI caption;
        private int capacity;
        private int page;

        [HarmonyPatch(typeof(BattleUnitInformationUI), nameof(BattleUnitInformationUI.SetAbnormalityCardList))]
        private static class AcquiredPages
        {
            private static void Prefix(BattleUnitInformationUI __instance, ref List<BattleEmotionCardModel> cards,
                BattleUnitModel ____currentUnit, GameObject ___ob_AbnormalityCardPanel,
                List<EmotionPassiveCardUI> ___AbnormalityCardList, TextMeshProUGUI ___txt_name)
            {
                if (!RaidBattle.Active || ___ob_AbnormalityCardPanel == null) return;
                var view = ___ob_AbnormalityCardPanel.GetComponent<BattleRewardDetails>();
                int slots = ___AbnormalityCardList.Count;
                if (!RaidBattle.PerFloorRewards(false) || ____currentUnit == null ||
                    ____currentUnit.faction != Faction.Player || slots == 0 || cards.Count <= slots)
                {
                    if (view != null) view.Hide();
                    return;
                }
                if (view == null)
                {
                    view = ___ob_AbnormalityCardPanel.AddComponent<BattleRewardDetails>();
                    view.panel = __instance;
                    view.CreateButton((RectTransform)___AbnormalityCardList[0].transform.parent, ___txt_name);
                    views.Add(view);
                }
                cards = view.SelectPage(____currentUnit, cards, slots);
            }
        }

        private List<BattleEmotionCardModel> SelectPage(BattleUnitModel owner, List<BattleEmotionCardModel> cards, int slots)
        {
            if (unit != owner) page = 0;
            unit = owner;
            allCards = cards;
            capacity = slots;
            int pages = (cards.Count + slots - 1) / slots;
            page = Mathf.Min(page, pages - 1);
            enabled = true;
            next.gameObject.SetActive(true);
            caption.text = RaidText.Get("NextPage", page + 1, pages);
            int start = page * slots;
            return cards.GetRange(start, Mathf.Min(slots, cards.Count - start));
        }

        private void CreateButton(RectTransform group, TextMeshProUGUI nativeFont)
        {
            var buttonObject = new GameObject("B.E.P Raid Acquired Pages", typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)buttonObject.transform;
            rect.SetParent(group.parent, false);
            rect.anchorMin = group.anchorMin;
            rect.anchorMax = group.anchorMax;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(210f, 36f);
            rect.anchoredPosition = group.anchoredPosition + Vector2.down * (group.rect.height * group.pivot.y + 4f);

            var image = buttonObject.GetComponent<Image>();
            image.color = new Color(0.12f, 0.09f, 0.06f, 0.95f);
            next = buttonObject.GetComponent<Button>();
            next.targetGraphic = image;
            next.onClick.AddListener(() => Move(1));
            var wheel = buttonObject.AddComponent<EventTrigger>();
            var scroll = new EventTrigger.Entry { eventID = EventTriggerType.Scroll };
            scroll.callback.AddListener(data =>
            {
                var pointer = (PointerEventData)data;
                if (pointer.scrollDelta.y == 0f) return;
                Move(pointer.scrollDelta.y > 0f ? -1 : 1);
                pointer.Use();
            });
            wheel.triggers.Add(scroll);
            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            var labelRect = (RectTransform)labelObject.transform;
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            // The left-hand native unit-info strip is reflected.
            if (Vector3.Dot(rect.TransformVector(Vector3.right), Vector3.right) < 0f)
                labelRect.localScale = new Vector3(-1f, 1f, 1f);
            caption = labelObject.GetComponent<TextMeshProUGUI>();
            caption.raycastTarget = false;
            caption.font = nativeFont.font;
            caption.fontSharedMaterial = nativeFont.fontSharedMaterial;
            caption.fontSize = 22f;
            caption.alignment = TextAlignmentOptions.Center;
            caption.color = new Color(1f, 0.85f, 0.6f);
        }

        private void Move(int delta)
        {
            if (allCards == null || allCards.Count <= capacity) return;
            int pages = (allCards.Count + capacity - 1) / capacity;
            page = (page + delta + pages) % pages;
            // Re-enter with the complete collection. The prefix gives the native
            // layout one page, preserving all five card tooltips and frame sizes.
            panel.SetAbnormalityCardList(allCards);
        }

        private void Hide()
        {
            unit = null;
            allCards = null;
            enabled = false;
            next.gameObject.SetActive(false);
        }

        internal static void EndRaid()
        {
            foreach (var view in views)
            {
                if (view == null) continue;
                view.Hide();
                Destroy(view.next.gameObject);
                Destroy(view);
            }
            views.Clear();
        }
    }
}
