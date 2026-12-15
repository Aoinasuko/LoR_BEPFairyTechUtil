using System;
using System.Collections.Generic;
using System.Linq;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal sealed class CoreFusionInventoryTab : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<UIEquipPageScrollList, UIBookListSortPanel> SortPanel =
            typeof(UIEquipPageScrollList).FieldRefAccess<UIBookListSortPanel>("bookSortFilter");
        private static readonly AccessTools.FieldRef<UIBookListSortPanel, UICustomTabsController> TabController =
            typeof(UIBookListSortPanel).FieldRefAccess<UICustomTabsController>("bookListFilterTabsController");
        private static readonly AccessTools.FieldRef<UIAlarmPopup, TextMeshProUGUI> AlarmText =
            typeof(UIAlarmPopup).FieldRefAccess<TextMeshProUGUI>("txt_alarm");
        private UICustomTabButton tab;
        private UICustomTabsController controller;
        private UIEquipPageScrollList list;

        private bool Selected
        {
            get
            {
                if (BEPFTU.Base.ExplorationServices.Active || controller == null || tab == null) return false;
                var tabs = controller.CustomTabs;
                int index = controller.GetCurrentIndex();
                return tabs != null && index >= 0 && index < tabs.Length && tabs[index] == tab;
            }
        }

        private void Setup(UIEquipPageScrollList owner)
        {
            list = owner;
            controller = TabController(GetComponent<UIBookListSortPanel>());
            var previous = controller.CustomTabs.Last();
            tab = Instantiate(previous, previous.transform.parent, false);
            tab.name = "BEP Fused Key Pages";
            tab.transform.SetSiblingIndex(previous.transform.GetSiblingIndex() + 1);
            var loader = tab.TabName.GetComponent<UITextDataLoader>();
            if (loader != null) { loader.key = ""; loader.enabled = false; }
            tab.TabName.enableAutoSizing = true;
            tab.TabName.fontSizeMin = Mathf.Min(12, tab.TabName.fontSize);
            tab.TabName.fontSizeMax = tab.TabName.fontSize;
            tab.TabName.enableWordWrapping = false;
            Array.Resize(ref controller.CustomTabs, controller.CustomTabs.Length + 1);
            int index = controller.CustomTabs.Length - 1;
            controller.CustomTabs[index] = tab;
            if (controller.CustomPanels.Length > 0 && controller.CustomPanels.Length <= index)
                Array.Resize(ref controller.CustomPanels, index + 1);
            tab.Init(index, controller);
            var lastNavigation = previous.selectable.navigation;
            var navigation = lastNavigation;
            navigation.selectOnLeft = previous.selectable;
            tab.selectable.navigation = navigation;
            lastNavigation.selectOnRight = tab.selectable;
            previous.selectable.navigation = lastNavigation;
            RefreshText();
            L10n.LanguageChanged += RefreshText;
        }

        private void RefreshText() => tab.TabName.text = L10n.Get("FusionInventoryTab");
        private void OnDestroy() => L10n.LanguageChanged -= RefreshText;

        private static bool IsFusionSlot(UIInvenEquipPageSlot slot, out CoreFusionInventoryTab view)
        {
            var owner = slot.GetEquipPageInventoryPanel()?.EquipPageScrollListPanel;
            view = owner == null ? null : SortPanel(owner).GetComponent<CoreFusionInventoryTab>();
            return view != null && view.Selected;
        }

        private void Select(BookModel book)
        {
            if (!CoreFusionStore.Recipes.TryGetValue(book.instanceId, out var recipe)) return;
            string basis = SourceName(recipe.Basis, recipe.BasisState);
            string material = SourceName(recipe.Material, recipe.MaterialState);
            string pair = L10n.Format("FusionDismantlePair", basis, material);
            string reason = CoreFusionStore.DismantleError(book);
            var popup = UIAlarmPopup.instance;
            if (reason != null) { popup.SetAlarmText(pair + "\n" + reason); return; }
            popup.SetAlarmText(UIAlarmType.PassiveSuccessionChange, UIAlarmButtonType.YesNo, yes =>
            {
                if (!yes || this == null || !list.isActiveAndEnabled || !Selected) return;
                if (!CoreFusionStore.TryDismantle(book, out var error)) { popup.SetAlarmText(error); return; }
                var panel = list.GetEquipPageInventoryPanel();
                panel.ReleaseSelectedSlot();
                panel.currentOverSlot = null;
                list.OnChangeBookSort();
                panel.UpdateLeftPanel();
                panel.UpdateRightPanel();
                UIControlManager.Instance.SelectSelectableForcely(tab.selectable);
            });
            bool missing = recipe.BasisState != FusionSource.Present || recipe.MaterialState != FusionSource.Present;
            AlarmText(popup).text = pair + "\n" + L10n.Get(missing ? "FusionDismantleBroken" :
                recipe.Legend == null || recipe.Legend.IsNone() ? "FusionDismantleConfirm" : "FusionDismantleConfirmLegacy");
        }

        private static string SourceName(LorId id, FusionSource state)
        {
            if (state != FusionSource.Present) return L10n.Format("FusionSourceMissing", id);
            var info = Singleton<BookXmlList>.Instance.GetData(id);
            return info != null && !info.isError ? info.Name : id.ToString();
        }

        [HarmonyPatch(typeof(UIEquipPageScrollList), nameof(UIEquipPageScrollList.OpenInit))]
        private static class AddTab
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(UIEquipPageScrollList __instance, UIBookListSortPanel ___bookSortFilter)
            {
                if (___bookSortFilter.GetComponent<CoreFusionInventoryTab>() == null)
                    ___bookSortFilter.gameObject.AddComponent<CoreFusionInventoryTab>().Setup(__instance);
            }
        }

        // The game treats an unknown tab index as an empty list. Our tab supplies
        // its own subset, then uses the native All path for grades and other filters.
        [HarmonyPatch(typeof(UIBookListSortPanel), nameof(UIBookListSortPanel.CheckBookListFilter))]
        private static class FusionTabState
        {
            private static void Postfix(UIBookListSortPanel __instance, ref BookFilterState __result)
            {
                var view = __instance.GetComponent<CoreFusionInventoryTab>();
                if (view != null && view.Selected) __result = BookFilterState.All;
            }
        }

        [HarmonyPatch(typeof(UIEquipPageScrollList), nameof(UIEquipPageScrollList.SetData))]
        private static class Filter
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(UIBookListSortPanel ___bookSortFilter, ref List<BookModel> books)
            {
                var view = ___bookSortFilter.GetComponent<CoreFusionInventoryTab>();
                if (view != null && view.Selected) books = books.FindAll(CoreFusionStore.HasFusionRecipe);
            }
        }

        [HarmonyPatch(typeof(UIInvenEquipPageSlot), nameof(UIInvenEquipPageSlot.OnPointerClick))]
        private static class Click
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(UIInvenEquipPageSlot __instance, BaseEventData data)
            {
                if (!IsFusionSlot(__instance, out var view)) return true;
                if (!__instance.IsEmptyBook && __instance.BookDataModel != null &&
                    UIControlManager.GetInpuTypeOf(data) != InputType.RightClick)
                    view.Select(__instance.BookDataModel);
                return false;
            }
        }

    }
}
