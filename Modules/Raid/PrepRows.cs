using System.Collections.Generic;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPRaidBattle
{
    internal sealed class PrepRows
    {
        private static readonly AccessTools.FieldRef<UIBattleSettingLibrarianInfoPanel, UICharacterStatInfoPanel> Stats =
            typeof(UIBattleSettingLibrarianInfoPanel).FieldRefAccess<UICharacterStatInfoPanel>("StatsInfo");
        private static readonly AccessTools.FieldRef<UIBattleSettingPanel, TextMeshProUGUI> UnitCount =
            typeof(UIBattleSettingPanel).FieldRefAccess<TextMeshProUGUI>("txt_AvailableUnitNumberText");

        private readonly UICharacterList list;
        private readonly RectTransform subRow;
        private readonly UICharacterSlot[] slots;
        private readonly Dictionary<RectTransform, Vector2> detailPositions = new Dictionary<RectTransform, Vector2>();
        private readonly RectTransform detailFrame;
        private readonly Vector2 frameSize;
        private readonly GameObject passiveList;
        private readonly bool passivesWereActive;
        private readonly RectTransform passiveScrollContent;
        private readonly Vector2 scrollPosition;
        private readonly Selectable previousEquipDown;
        private readonly Selectable previousDeckUp;
        private readonly TextMeshProUGUI caption;
        private readonly GameObject originalCount;
        private readonly bool countWasActive;
        private readonly TextMeshProUGUI count;

        internal PrepRows(UIBattleSettingPanel panel, UICharacterList list)
        {
            this.list = list;
            // Clone the native horizontal layout as one object. Persistent UnityEvents
            // and navigation references between slots are remapped to the same row.
            var original = (RectTransform)list.slotList[0].transform.parent;
            subRow = Object.Instantiate(original, original.parent, false);
            subRow.name = "B.E.P Raid Sub Floor";
            subRow.anchoredPosition = original.anchoredPosition + Vector2.down * (original.rect.height + 16f);
            slots = subRow.GetComponentsInChildren<UICharacterSlot>(true);
            foreach (var slot in slots) slot.Initialize();

            // Use the passive list's vertical space for the stats. The deck and
            // detail root keep their native width, scale and bottom alignment.
            var info = panel.InfoRightPanel;
            float drop = original.rect.height + 8f;
            var background = info.transform.Find("[Rect]Frame");
            Offset(info.transform.Find("[Rect]UpperStatInfo"), drop);
            Offset(info.transform.Find("[Rect]Clicked"), drop);
            Offset(Stats(info).transform, drop);
            if (background != null)
            {
                Offset(background.Find("[Image]BgFrame"), drop);
                Offset(background.Find("[Image]UpperInfoLineFrame"), drop);
                Offset(background.Find("[Image]InfoCenterLineFrame"), drop);
                detailFrame = background.Find("[Image]UpperFrame") as RectTransform;
                if (detailFrame != null)
                {
                    frameSize = detailFrame.sizeDelta;
                    detailFrame.sizeDelta = frameSize - Vector2.up * drop;
                    Offset(detailFrame, drop * 0.5f);
                }
            }
            passiveList = info.passiveSlotsPanel.transform.parent.gameObject;
            passivesWereActive = passiveList.activeSelf;
            var passiveScroll = passiveList.GetComponentInChildren<ScrollRect>(true);
            if (passiveScroll != null && passiveScroll.content != null)
            {
                passiveScrollContent = passiveScroll.content;
                scrollPosition = passiveScrollContent.anchoredPosition;
            }
            passiveList.SetActive(false);
            previousEquipDown = info.equipPageSelectable.navigation.selectOnDown;
            previousDeckUp = info.BattlePageSelectable.navigation.selectOnUp;
            info.equipPageSelectable.SetNavigationObject(NavigationDir.Down, info.BattlePageSelectable);
            info.BattlePageSelectable.SetNavigationObject(NavigationDir.Up, info.equipPageSelectable);

            var source = UnitCount(panel);
            originalCount = source.transform.parent.gameObject;
            countWasActive = originalCount.activeSelf;
            originalCount.SetActive(false);
            var countPosition = ((RectTransform)originalCount.transform).anchoredPosition;
            count = Label(originalCount.transform.parent, source, "B.E.P Raid Deployment", countPosition, 470f, 25f);
            caption = Label(panel.button_Back.transform, source, "B.E.P Raid Floor Selection", new Vector2(0f, 52f), 810f, 25f);
            caption.color = new Color(1f, 0.83f, 0.55f);
        }

        private void Offset(Transform target, float down)
        {
            if (!(target is RectTransform rect)) return;
            detailPositions.Add(rect, rect.anchoredPosition);
            rect.anchoredPosition += Vector2.down * down;
        }

        private static TextMeshProUGUI Label(Transform parent, TextMeshProUGUI source, string name,
                                              Vector2 position, float width, float fontSize)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            var label = obj.AddComponent<TextMeshProUGUI>();
            // TMP initializes its RectTransform on first enable. Size it afterwards.
            var rect = label.rectTransform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(width, 42f);
            rect.anchoredPosition = position;
            label.font = source.font;
            label.fontSharedMaterial = source.fontSharedMaterial;
            label.color = source.color;
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 21f;
            label.fontSizeMax = label.fontSize = fontSize;
            label.enableWordWrapping = false;
            return label;
        }

        internal void ShowCount(int deployed)
        {
            count.text = TextDataModel.GetText("ui_battlesetting_selectedunitnumber") + " " + deployed + "/10";
        }

        internal void Bind(UIBattleSettingPanel panel, List<UnitBattleDataModel> sub)
        {
            var floor = RaidBattle.Sub;
            var color = floor == SephirahType.Binah
                ? UIColorManager.Manager.GetSephirahGlowColor(floor)
                : UIColorManager.Manager.GetSephirahColor(floor);
            var portraits = SingletonBehavior<UICharacterRenderer>.Instance;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (i < sub.Count)
                {
                    var member = sub[i];
                    portraits.SetCharacter(member.unitData, 11 + i);
                    slot.SetBattleCharacter(member);
                    if (!member.isDead)
                    {
                        slot.SetToggle(true);
                        slot.SetYesToggleState();
                        panel.currentAvailbleUnitslots.Add(slot);
                    }
                }
                else slot.SetDisabledSlot();

                slot.SetOriginalFrameColor(color);
                slot.SetToggleColor(color);
                slot.SetSelected(list.currentSelectedSlot == slot && i < sub.Count);
                if (i < list.slotList.Count)
                {
                    var upper = list.slotList[i].Selectable;
                    upper.SetNavigationObject(NavigationDir.Down, i < sub.Count ? slot.Selectable : panel.InfoRightPanel.equipPageSelectable);
                    slot.Selectable.SetNavigationObject(NavigationDir.Up, upper);
                    slot.Selectable.SetNavigationObject(NavigationDir.Down, panel.InfoRightPanel.equipPageSelectable);
                }
            }
            string mainName = FloorName(RaidBattle.Main);
            string subName = FloorName(floor);
            caption.text = RaidText.Get(RaidBattle.Locked ? "Floors" : "ChooseFloors", mainName, subName);
        }

        private static string FloorName(SephirahType floor) =>
            TextDataModel.GetText("ui_" + floor.ToString().ToLowerInvariant() + "floor");

        internal void RefreshHealth(UnitDataModel unit)
        {
            foreach (var slot in slots)
                if (!slot._isEmptyslot && slot._unitData == unit) slot.ReloadHpBattleSettingSlot();
        }

        internal void Close(UIBattleSettingPanel panel)
        {
            if (list != null)
            {
                if (list.currentSelectedSlot != null && list.currentSelectedSlot.transform.IsChildOf(subRow))
                    list.ReleaseCurrentSlot();
                var librarians = (UILibrarianCharacterListPanel)UI.UIController.Instance.GetUIPanel(UIPanelType.CharacterList_Right);
                librarians.SetSelectableDownNavigation(panel.InfoRightPanel.equipPageSelectable);
                librarians.SelectablePanel.ChildSelectable = librarians.GetFirstSelectable();
                panel.currentAvailbleUnitslots.RemoveAll(slot => slot != null && slot.transform.IsChildOf(subRow));
            }
            foreach (var saved in detailPositions)
                if (saved.Key != null) saved.Key.anchoredPosition = saved.Value;
            if (detailFrame != null) detailFrame.sizeDelta = frameSize;
            if (passiveList != null) passiveList.SetActive(passivesWereActive);
            if (passiveScrollContent != null) passiveScrollContent.anchoredPosition = scrollPosition;
            var info = panel.InfoRightPanel;
            var equipNavigation = info.equipPageSelectable.navigation;
            equipNavigation.selectOnDown = previousEquipDown;
            info.equipPageSelectable.navigation = equipNavigation;
            var deckNavigation = info.BattlePageSelectable.navigation;
            deckNavigation.selectOnUp = previousDeckUp;
            info.BattlePageSelectable.navigation = deckNavigation;
            if (subRow != null)
            {
                subRow.gameObject.SetActive(false);
                Object.Destroy(subRow.gameObject);
            }
            if (caption != null) Object.Destroy(caption.gameObject);
            if (count != null) Object.Destroy(count.gameObject);
            if (originalCount != null) originalCount.SetActive(countWasActive);
        }
    }
}
