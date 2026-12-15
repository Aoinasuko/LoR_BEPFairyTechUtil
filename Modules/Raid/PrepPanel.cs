using System.Collections.Generic;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPRaidBattle
{
    internal static class PrepPanel
    {
        private static PrepRows rows;

        private static bool InPreparation => RaidBattle.Active && UI.UIController.Instance.CurrentUIPhase == UIPhase.BattleSetting;

        private static UIBattleSettingPanel Setting =>
            (UIBattleSettingPanel)UI.UIController.Instance.GetUIPanel(UIPanelType.BattleSetting);

        [HarmonyPatch(typeof(UILibrarianCharacterListPanel), nameof(UILibrarianCharacterListPanel.SetLibrarianCharacterListPanel_Battle))]
        private static class RefreshLibrarians
        {
            private static readonly System.Reflection.MethodInfo RefreshFrame =
                typeof(UILibrarianCharacterListPanel).Method("UpdateFrameToSephirahInBattle");

            private static bool Prefix(UILibrarianCharacterListPanel __instance, UICharacterList ___CharacterList)
            {
                if (!InPreparation) return true;

                var panel = Setting;
                var main = RaidBattle.Roster(RaidBattle.Main);
                __instance.SetCharacterRenderer(main, false);
                ___CharacterList.InitUnitListFromBattleData(main);
                RefreshFrame.Invoke(__instance, new object[] { RaidBattle.Main });

                if (rows == null) rows = new PrepRows(panel, ___CharacterList);
                rows.Bind(panel, RaidBattle.Roster(RaidBattle.Sub));
                panel.SetAvailibleText();
                return false;
            }
        }

        [HarmonyPatch(typeof(UIBattleSettingPanel), nameof(UIBattleSettingPanel.SetToggles))]
        private static class MainDeployment
        {
            private static bool Prefix(UIBattleSettingPanel __instance)
            {
                if (!InPreparation) return true;
                foreach (var slot in __instance.currentAvailbleUnitslots)
                {
                    slot.SetToggle(true);
                    slot.SetYesToggleState();
                }
                return false;
            }
        }

        [HarmonyPatch(typeof(UIBattleSettingPanel), nameof(UIBattleSettingPanel.SelectedToggles))]
        private static class InspectDeployed
        {
            private static bool Prefix(UICharacterSlot slot)
            {
                if (!InPreparation) return true;
                slot.OnSelect();
                return false;
            }
        }

        [HarmonyPatch(typeof(UIBattleSettingPanel), nameof(UIBattleSettingPanel.SetAvailibleText))]
        private static class CountLibrarians
        {
            private static bool Prefix(UIBattleSettingPanel __instance)
            {
                if (!InPreparation) return true;
                rows?.ShowCount(__instance.GetAddedBattleUnitValue());
                return false;
            }
        }

        [HarmonyPatch(typeof(UIBattleSettingPanel), nameof(UIBattleSettingPanel.SetButtonText))]
        private static class CountFloors
        {
            private static void Postfix(TextMeshProUGUI ___txt_FloorText)
            {
                if (InPreparation) ___txt_FloorText.text = TextDataModel.GetText("ui_battlesetting_possiblefloor") + " 2";
            }
        }

        // The native panel cancels on right-button down, before the pointer-click
        // callback. Reserve only the topmost floor button so other panels keep Cancel.
        [HarmonyPatch(typeof(UIBattleSettingPanel), "Update")]
        private static class RightButton
        {
            private static readonly List<RaycastResult> Hits = new List<RaycastResult>();

            private static bool Prefix()
            {
                if (!InPreparation || !Input.GetMouseButtonDown(1) || EventSystem.current == null) return true;
                var pointer = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
                Hits.Clear();
                EventSystem.current.RaycastAll(pointer, Hits);
                if (Hits.Count == 0) return true;
                var hit = Hits[0].gameObject;
                Hits.Clear();
                return hit.GetComponentInParent<UISephirahButton>() == null &&
                       hit.GetComponentInParent<UISephirahSelectionButton>() == null;
            }
        }

        // The shipped tabs forward pointer clicks to UICustomSelectable.OnSubmit.
        // Its first branch discards right clicks before invoking the floor button.
        [HarmonyPatch(typeof(UICustomSelectable), nameof(UICustomSelectable.OnSubmit))]
        private static class ForwardFloorRightClick
        {
            private static bool Prefix(UICustomSelectable __instance, BaseEventData eventData)
            {
                if (!(eventData is PointerEventData pointer) || pointer.button != PointerEventData.InputButton.Right ||
                    !InPreparation || !__instance.IsInteractable()) return true;
                var tab = __instance.GetComponent<UISephirahSelectionButton>();
                if (tab != null)
                {
                    tab.OnClickButton(eventData);
                    return false;
                }
                var graph = __instance.GetComponentInParent<UISephirahButton>();
                if (graph == null || graph.selectable != __instance) return true;
                graph.OnPointerClick(eventData);
                return false;
            }
        }

        [HarmonyPatch(typeof(UISephirahButton), nameof(UISephirahButton.OnPointerClick))]
        private static class GraphClick
        {
            private static bool Prefix(UISephirahButton __instance, BaseEventData eventData)
            {
                if (!InPreparation) return true;
                HandleClick(__instance.sephirahType, eventData);
                return false;
            }
        }

        [HarmonyPatch(typeof(UISephirahSelectionButton), nameof(UISephirahSelectionButton.OnClickButton))]
        private static class TabClick
        {
            private static bool Prefix(UISephirahSelectionButton __instance, BaseEventData data)
            {
                if (!InPreparation) return true;
                HandleClick(__instance.Sephirah, data);
                return false;
            }
        }

        private static void HandleClick(SephirahType floor, BaseEventData data)
        {
            var pointer = data as PointerEventData;
            if (pointer != null && pointer.button == PointerEventData.InputButton.Middle) return;
            var popups = SingletonBehavior<UIPopupWindowManager>.Instance;
            if ((popups != null && popups.AllCheckOpen()) || (UIAlarmPopup.instance != null && UIAlarmPopup.instance.IsOpened())) return;
            Choose(floor, pointer != null && pointer.button == PointerEventData.InputButton.Right);
        }

        private static void Choose(SephirahType floor, bool selectingSub)
        {
            if (RaidBattle.Locked || floor == (selectingSub ? RaidBattle.Sub : RaidBattle.Main)) return;
            var panel = Setting;
            var button = panel.FindSephirahButton(floor);
            if (button == null || button.State != UISephirahButton.ButtonState.Open) return;
            var main = selectingSub ? RaidBattle.Main : floor;
            var sub = selectingSub ? floor : RaidBattle.Sub;
            if (main == sub)
            {
                main = RaidBattle.Sub;
                sub = RaidBattle.Main;
            }
            if (!RaidBattle.SelectFloors(main, sub)) return;

            if (panel.CurrentSephirahType != main)
            {
                var selected = panel.FindSephirahButton(main);
                selected.SetButtonHighlightedState(UISephirahButton.UISephirahButtonType.Selected);
                panel.SetNextSephirah(selected);
                panel.SetEndButtonAnim();
            }
            else
            {
                // Rebinding the sub row can invalidate the unit in the equipment editor.
                var librarians = (UILibrarianCharacterListPanel)UI.UIController.Instance.GetUIPanel(UIPanelType.CharacterList_Right);
                librarians.SetLibrarianCharacterListPanel_Battle();
                librarians.SelectValidFirstCharacter();
                panel.CloseEditPageForcely();
            }
            UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
        }

        [HarmonyPatch(typeof(UICharacterListPanel), nameof(UICharacterListPanel.RefreshBattleUnitDataModel))]
        private static class RefreshHealth
        {
            private static void Postfix(UICharacterListPanel __instance, UnitDataModel data)
            {
                if (InPreparation && __instance is UILibrarianCharacterListPanel) rows?.RefreshHealth(data);
            }
        }

        [HarmonyPatch(typeof(UIBattleSettingPanel), nameof(UIBattleSettingPanel.OnClose))]
        private static class LeavePreparation
        {
            private static void Prefix(UIBattleSettingPanel __instance)
            {
                rows?.Close(__instance);
                rows = null;
            }
        }
    }
}
