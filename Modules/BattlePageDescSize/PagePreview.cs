using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.BattlePageDescSize
{
    internal sealed class PagePreview
    {
        private readonly UIDetailCardSlot slot;
        private readonly RectTransform root;
        private readonly GameObject ability;
        private readonly TextMeshProUGUI self;
        private readonly List<UIDetailCardDescSlot> dice;

        internal PagePreview(RectTransform bounds)
        {
            var page = UI.UIController.Instance.GetUIPanel(UIPanelType.Page);
            var equip = page.GetComponentInChildren<UICardEquipInfoPanel>(true);
            slot = Object.Instantiate(equip.GetComponentInChildren<UIDetailCardSlot>(true), bounds, false);
            root = (RectTransform)slot.transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one * (bounds.rect.height / 288f);
            slot.gameObject.SetActive(true);
            slot.SetActiveSlot(true);
            AccessTools.Field(typeof(UIDetailCardSlot), "OnKeyword").SetValue(slot, false);
            // A localized page with a long effect, three dice and separate on-hit text.
            slot.SetData(new DiceCardItemModel(ItemXmlDataList.instance.GetCardItem(new LorId(610008))));
            ability = (GameObject)AccessTools.Field(typeof(UIDetailCardSlot), "ob_selfAbility").GetValue(slot);
            self = (TextMeshProUGUI)AccessTools.Field(typeof(UIDetailCardSlot), "txt_selfAbility").GetValue(slot);
            dice = (List<UIDetailCardDescSlot>)AccessTools.Field(typeof(UIDetailCardSlot), "rightDescSlotList").GetValue(slot);
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            foreach (var selectable in root.GetComponentsInChildren<Selectable>(true)) selectable.enabled = false;
            var original = Object.Instantiate(root, bounds, false);
            original.anchoredPosition = new Vector2(-315, 0) - new Vector2(32, 11) * root.localScale.x;
        }

        internal void Show(float scale)
        {
            DescriptionLayout.Restore(slot);
            DescriptionLayout.Library(slot, ability, self, dice, null, scale);
            root.anchoredPosition = new Vector2(255, 0) - new Vector2(32 + 46 * (scale - 1), 21 - 10 * scale) * root.localScale.x;
        }
    }
}
