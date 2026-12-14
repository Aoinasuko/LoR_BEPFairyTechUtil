using System;
using System.Collections.Generic;
using System.Reflection;
using BEPFTU.Base;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPFTU.PageExplorationBattle
{
    internal static class ExplorationUI
    {
        internal static string Text(string jp, string en) => TextDataModel.CurrentLanguage == "jp" ? jp : en;
        internal static string Title => Text("ページ探索バトル", "Page Exploration Battle");

        internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        internal static void Close()
        {
            DangerPicker.Close();
            CoreSearch.Close();
            portraits.Clear();
        }

        // Refresh from the actual inventories. Reopening the phase would also clear the search.
        internal static void Refresh()
        {
            var ui = UI.UIController.Instance;
            if (!ui || !Exploration.Active || Reception.Active) return;
            if (ui.CurrentUIPhase == UIPhase.Main_ItemList)
            {
                var panel = (UIEquipPageInventoryPanel)ui.GetUIPanel(UIPanelType.ItemList);
                panel.UpdateLeftPanel();
                panel.HidePreviewPanel();
                panel.currentOverSlot = null;
                panel.EquipPageScrollListPanel.OnChangeBookSort();
            }
            else if (ui.CurrentUIPhase == UIPhase.Librarian_CardList)
            {
                var list = ((UICardPanel)ui.GetUIPanel(UIPanelType.Page)).InvenCardList;
                list.HideDetailSlotByInventory();
                list.currentOverSlot = null;
                list.SetData(Singleton<InventoryModel>.Instance.GetCardList(), ui.CurrentUnit);
            }
        }

        [HarmonyPatch(typeof(UITitlePanel), nameof(UITitlePanel.OnUpdatePhase))]
        private static class LibraryTitle
        {
            private static void Postfix(TextMeshProUGUI ___mainTitleText, TextMeshProUGUI ___subTitleText)
            {
                if (!Exploration.Active) return;
                switch (UI.UIController.Instance.CurrentUIPhase)
                {
                    case UIPhase.Sephirah:
                        SetTitle(___mainTitleText, Title);
                        break;
                    case UIPhase.Main_ItemList:
                    case UIPhase.Librarian_CardList:
                        SetTitle(___subTitleText, Text("探索・", "Exploration · ") + ___subTitleText.text);
                        break;
                }
            }

            private static void SetTitle(TextMeshProUGUI label, string title)
            {
                var width = Mathf.Max(1, label.GetPreferredValues(title).x);
                int percent = Mathf.FloorToInt(96 * label.rectTransform.rect.width / width);
                label.text = label.richText && percent > 0 && percent < 100
                    ? "<size=" + percent + "%>" + title + "</size>" : title;
            }
        }

        // The native sidebar resets interactability when it slides in and out.
        [HarmonyPatch]
        private static class LibraryButtons
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIControlButtonPanel), nameof(UIControlButtonPanel.UpdateButtons));
                yield return AccessTools.Method(typeof(UIControlButtonPanel), nameof(UIControlButtonPanel.OnPointerEnterPanel));
                yield return AccessTools.Method(typeof(UIControlButtonPanel), nameof(UIControlButtonPanel.OnPointerExitPanel));
            }

            [HarmonyAfter(ModPaths.PackageId + ".ExtraMenu")]
            private static void Postfix(List<UIMenuItem> ___menuItems, UICustomSelectablePanel ___selectablePanel)
            {
                if (!Exploration.Active) return;
                foreach (var item in ___menuItems)
                {
                    switch (item.TapState)
                    {
                        case UIMainMenuTap.FloorFeedingBook:
                        case UIMainMenuTap.Story:
                            item.SetDisabled();
                            break;
                        case UIMainMenuTap.Invitation:
                            item.SetActiveOrigin(true);
                            if (UI.UIController.Instance.CurrentUIPhase == UIPhase.Sephirah)
                            {
                                if (item.IsDisabled) item.SetTargetActive();
                                ___selectablePanel.interactable = true;
                                ___selectablePanel.ChildSelectable = item.selectable;
                            }
                            item.SetSelectedButton(false);
                            break;
                    }
                }
            }
        }

        [HarmonyPatch(typeof(UIControlButtonPanel), nameof(UIControlButtonPanel.OnClickCallInvtationPhase))]
        private static class Invitation
        {
            private static bool Prefix(BaseEventData __0)
            {
                if (!Exploration.Active) return true;
                if (!Reception.Active && UIControlManager.GetInpuTypeOf(__0) != InputType.RightClick)
                {
                    try { DangerPicker.Open(); }
                    catch (Exception ex) { Report(ex); }
                }
                return false;
            }
        }

        internal static void Report(Exception error)
        {
            Debug.LogError("[BEPFTU.PageExplorationBattle] " + error);
            UIAlarmPopup.instance.SetAlarmText(Title + "\n" + error.GetBaseException().Message);
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.CanPassiveSuccession))]
        private static class DisableAttribution
        {
            private static void Postfix(ref bool __result)
            {
                if (Exploration.Active) __result = false;
            }
        }

        [HarmonyPatch]
        private static class DisableOtherActions
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIControlButtonPanel), nameof(UIControlButtonPanel.OnClickFeedBookButton));
                yield return AccessTools.Method(typeof(UIControlButtonPanel), nameof(UIControlButtonPanel.OnClickStoryArchivesButton));
                yield return AccessTools.Method(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.SetData));
                yield return AccessTools.Method(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.SetDataOnly));
            }

            [HarmonyPriority(Priority.First)]
            private static bool Prefix() => !Exploration.Active;
        }

        // All seven chapters are available even if the campaign has only unlocked Canard.
        [HarmonyPatch(typeof(UIStoryGradeFilter), nameof(UIStoryGradeFilter.Activate))]
        private static class ShowAllGrades
        {
            private static void Postfix(List<UIStoryGradeFilterSlot> ___gradeSlots)
            {
                if (Exploration.Active)
                    foreach (var slot in ___gradeSlots) slot.gameObject.SetActive(true);
            }
        }

        [HarmonyPatch]
        private static class CoreGroupHeading
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIInvenEquipPageListSlot), nameof(UIInvenEquipPageListSlot.SetBooksData));
                yield return AccessTools.Method(typeof(UISettingInvenEquipPageListSlot), nameof(UISettingInvenEquipPageListSlot.SetBooksData));
            }

            private static void Postfix(UIStoryKeyData __1, TextMeshProUGUI ___txt_StoryName,
                Image ___img_Icon, Image ___img_IconGlow)
            {
                if (__1?.workshopId != ExplorationGenerator.PackageId || __1.chapter < 1 || __1.chapter > 7) return;
                ___txt_StoryName.text = (Exploration.Active ? "" : Text("探索・", "Exploration / ")) + Exploration.DangerName(__1.chapter);
                var icon = UISpriteDataManager.instance._bookGradeFilterIcon[__1.chapter - 1];
                ___img_Icon.sprite = icon.icon;
                ___img_IconGlow.sprite = icon.iconGlow;
            }
        }

        // BattleDiceCardUI only checks Workshop artwork for mod IDs, unlike the
        // library preview. The same generated pages can also be used outside exploration.
        [HarmonyPatch(typeof(CustomizingCardArtworkLoader), nameof(CustomizingCardArtworkLoader.GetSpecificArtworkSprite))]
        private static class CardArtwork
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(string id, string name, ref Sprite __result)
            {
                if (id != ExplorationGenerator.PackageId || __result != null || string.IsNullOrEmpty(name)) return;
                foreach (char ch in name)
                    if (ch != '_' && !char.IsLetterOrDigit(ch)) return;
                __result = Singleton<AssetBundleManagerRemake>.Instance.LoadCardSprite(name);
            }
        }

        // Workshop IDs would otherwise all resolve to the same generic portrait.
        // Borrow the game's own thumbnail for the chosen character skin where it exists.
        private static readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>();

        [HarmonyPatch]
        private static class SkinThumbnail
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BookModel), nameof(BookModel.GetThumbSprite));
                yield return AccessTools.Method(typeof(BookXmlInfo), nameof(BookXmlInfo.GetThumbSprite));
            }

            private static bool Prefix(object __instance, ref Sprite __result)
            {
                var book = __instance is BookModel model ? model.ClassInfo : (BookXmlInfo)__instance;
                if (book?.workshopID != ExplorationGenerator.PackageId || book.CharacterSkin == null || book.CharacterSkin.Count == 0)
                    return true;
                string skin = book.GetCharacterSkin();
                if (string.IsNullOrEmpty(skin)) return true;
                if (!portraits.TryGetValue(skin, out var portrait))
                {
                    foreach (var candidate in Singleton<BookXmlList>.Instance.GetList())
                    {
                        if (!candidate.id.IsBasic() || candidate.CharacterSkin?.Contains(skin) != true) continue;
                        portrait = candidate.GetThumbSprite();
                        if (portrait) break;
                    }
                    portraits[skin] = portrait;
                }
                if (!portrait) return true;
                __result = portrait;
                return false;
            }
        }
    }
}
