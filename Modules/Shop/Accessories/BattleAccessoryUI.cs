using System.Collections.Generic;
using BattleCharacterProfile;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPLibraryShop
{
    internal sealed class BattleAccessoryUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const string ViewName = "BEP LibraryShop Equipped Accessory";
        private AccessoryDef accessory;
        private AccessoryHoverPopup popup;

        // Both battle inspectors arrange the acquired pages in a horizontal layout.
        // The right-hand inspector stores its five native slots in reverse sibling order.
        [HarmonyPatch(typeof(BattleUnitInformationUI), nameof(BattleUnitInformationUI.SetAbnormalityCardList))]
        private static class AcquiredPages
        {
            private static void Postfix(BattleUnitModel ____currentUnit, List<EmotionPassiveCardUI> ___AbnormalityCardList)
            {
                var slots = ___AbnormalityCardList;
                if (slots == null || slots.Count == 0) return;
                var first = (RectTransform)slots[0].transform;
                var view = Bind(first.parent, AccessoryBattle.Equipped(____currentUnit));
                if (view == null) return;

                var rect = (RectTransform)view.transform;
                rect.sizeDelta = Vector2.Scale(first.rect.size, new Vector2(
                    Mathf.Abs(first.localScale.x), Mathf.Abs(first.localScale.y)));
                if (slots.Count > 1 && first.GetSiblingIndex() > slots[slots.Count - 1].transform.GetSiblingIndex())
                    rect.SetAsFirstSibling();
                var face = AccessoryVisual.Child(rect, "Card face");
                AccessoryVisual.Stretch(face);
                AccessoryVisual.Face(face, view.accessory);
            }
        }

        [HarmonyPatch(typeof(BattleUnitProfileInfoUI_EmotionLvTooltip), nameof(BattleUnitProfileInfoUI_EmotionLvTooltip.OnPointerEnter))]
        private static class EmotionLevelTooltip
        {
            private static void Postfix(BattleCharacterProfileUI ____characterProfileUI, VerticalLayoutGroup ____layout,
                List<BattleUnitProfileInfoUI_EmotionLvTooltip_Slot> ____slotList)
            {
                if (____layout == null || ____slotList == null || ____slotList.Count == 0) return;
                var view = Bind(____layout.transform, AccessoryBattle.Equipped(____characterProfileUI?.UnitModel));
                if (view == null) return;

                var rect = (RectTransform)view.transform;
                var template = (RectTransform)____slotList[0].transform;
                rect.sizeDelta = new Vector2(template.rect.width, 250);
                // Use the native frame and backdrop separately from the five level-bonus slots.
                foreach (var part in new[] { "[Image]Bg", "[Image]Frame" })
                {
                    var original = template.Find(part);
                    if (original != null)
                        Instantiate(original.gameObject, rect, false);
                }
                var thumb = AccessoryVisual.Child(rect, "Accessory thumbnail");
                thumb.sizeDelta = new Vector2(142, 213);
                thumb.anchoredPosition = new Vector2(-rect.rect.width * .5f + 90, 0);
                AccessoryVisual.Face(thumb, view.accessory);

                // Reuse the localized card typeface and its Japanese fallback glyphs.
                var font = thumb.GetComponentInChildren<TextMeshProUGUI>(true).font;
                var titleArea = AccessoryVisual.Child(rect, "Accessory name");
                titleArea.sizeDelta = new Vector2(rect.rect.width - 200, 85);
                titleArea.anchoredPosition = new Vector2(75, 0);
                var title = AccessoryVisual.Label(titleArea, font, view.accessory.Name, 36);
                title.alignment = TextAlignmentOptions.MidlineLeft;
                title.color = Color.Lerp(UIColorManager.Manager.GetCardRarityColor(view.accessory.Rarity), Color.white, .6f);
                foreach (Transform child in rect)
                    foreach (var graphic in child.GetComponentsInChildren<Graphic>(true))
                        graphic.raycastTarget = false;
            }
        }

        private static BattleAccessoryUI Bind(Transform parent, AccessoryDef definition)
        {
            var root = parent.Find(ViewName);
            if (definition == null)
            {
                if (root != null) root.gameObject.SetActive(false);
                return null;
            }
            var view = root != null ? root.GetComponent<BattleAccessoryUI>()
                : AccessoryVisual.Child(parent, ViewName).gameObject.AddComponent<BattleAccessoryUI>();
            view.gameObject.SetActive(true);
            if (view.accessory == definition) return null;
            view.accessory = definition;
            view.HidePopup();
            var hitArea = view.GetComponent<Image>() ?? view.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.raycastTarget = true;
            foreach (Transform child in view.transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            return view;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (popup == null && accessory != null)
                popup = AccessoryHoverPopup.Show((RectTransform)transform, accessory, eventData, "BEP LibraryShop Accessory Detail");
        }

        public void OnPointerExit(PointerEventData eventData) => HidePopup();
        private void OnDisable() => HidePopup();

        private void HidePopup()
        {
            if (popup != null) popup.Hide();
            popup = null;
        }
    }
}
