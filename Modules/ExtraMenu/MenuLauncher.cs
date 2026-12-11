using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BEPExMenu
{
    [HarmonyPatch(typeof(UIControlButtonPanel), nameof(UIControlButtonPanel.UpdateButtons))]
    internal static class SidebarPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(UIControlButtonPanel __instance, List<UIMenuItem> ___menuItems)
        {
            var launcher = __instance.GetComponent<MenuLauncher>() ?? __instance.gameObject.AddComponent<MenuLauncher>();
            launcher.Refresh(___menuItems);
        }
    }

    internal sealed class MenuLauncher : MonoBehaviour
    {
        internal static MenuLauncher Current { get; private set; }
        internal static bool HasLibraryDialog =>
            (UIAlarmPopup.instance && UIAlarmPopup.instance.IsOpened())
            || (UI.UIController.Instance && UI.UIController.Instance.AllCheckOpen());
        private UIMenuItem archive;
        private UIMenuItem item;
        private Selectable formerDown;
        private string language;
        private FontType fontType;
        private static Sprite icon;

        internal void Refresh(List<UIMenuItem> items)
        {
            bool library = UI.UIController.Instance.CurrentUIPhase == UIPhase.Sephirah;
            if (library) Current = this;
            bool visible = library && LibraryModel.Instance.ClearInfo.GetClearCount(2) > 0;
            if (visible && item == null)
            {
                archive = items.Find(x => x.TapState == UIMainMenuTap.Story);
                var feed = items.Find(x => x.TapState == UIMainMenuTap.FloorFeedingBook);
                if (!archive || !feed) return;
                CreateItem(feed);
            }
            if (!item) return;
            item.gameObject.SetActive(visible);
            if (!visible)
            {
                RestoreNavigation();
                return;
            }

            RefreshLabel();
            var nav = archive.selectable.navigation;
            if (nav.selectOnDown != item.selectable)
            {
                formerDown = nav.selectOnDown;
                var itemNavigation = nav;
                itemNavigation.selectOnUp = archive.selectable;
                item.selectable.navigation = itemNavigation;
                nav.selectOnDown = item.selectable;
                archive.selectable.navigation = nav;
            }
            item.SetActiveSlot(true);
            item.SetSelectedButton(false);
            item.SetTargetActive();
        }

        private void CreateItem(UIMenuItem feed)
        {
            item = Instantiate(archive, archive.transform.parent, false);
            item.name = "BepExMenuLauncher";
            var rect = (RectTransform)item.transform;
            rect.anchoredPosition += ((RectTransform)archive.transform).anchoredPosition
                - ((RectTransform)feed.transform).anchoredPosition;

            var loader = item.text.GetComponent<UITextDataLoader>();
            loader.key = string.Empty;
            fontType = (FontType)AccessTools.Field(typeof(UITextDataLoader), "fontType").GetValue(loader);
            item.text.enableAutoSizing = true;
            item.text.enableWordWrapping = false;
            item.text.fontSizeMin = 16f;
            item.text.fontSizeMax = archive.text.fontSize;

            var nativeIcon = (Image)AccessTools.Field(typeof(UIMenuItem), "icon").GetValue(item);
            if (!icon) icon = ModImage.Load(Entry.ModDirectory, "ArtWork/MenuMore.png", "Library menu");
            // The native icon animator can replace its underlying sprite on hover.
            nativeIcon.overrideSprite = icon;
            nativeIcon.preserveAspect = true;

            item.selectable.ChildSelectable = null;
            item.selectable.SubmitEvent = new UnityEventBasedata();
            item.selectable.SubmitEvent.AddListener(OpenFromButton);
            var trigger = item.selectable.GetComponent<EventTrigger>();
            trigger.triggers.RemoveAll(e => e.eventID == EventTriggerType.PointerClick || e.eventID == EventTriggerType.Submit);
            foreach (var kind in new[] { EventTriggerType.PointerClick, EventTriggerType.Submit })
            {
                var entry = new EventTrigger.Entry { eventID = kind };
                entry.callback.AddListener(OpenFromButton);
                trigger.triggers.Add(entry);
            }
        }

        private void RefreshLabel()
        {
            language = TextDataModel.CurrentLanguage;
            var fonts = SingletonBehavior<LocalizedFontSetter>.Instance;
            if (fonts != null) fonts.SetLocalizedFont(item.text, fontType);
            item.text.text = ExText.Get("Title");
        }

        private void LateUpdate()
        {
            if (item && item.gameObject.activeInHierarchy && language != TextDataModel.CurrentLanguage) RefreshLabel();
        }

        private void RestoreNavigation()
        {
            if (!archive || !item) return;
            var nav = archive.selectable.navigation;
            if (nav.selectOnDown != item.selectable) return;
            nav.selectOnDown = formerDown;
            archive.selectable.navigation = nav;
        }

        private void OnDestroy()
        {
            RestoreNavigation();
            if (Current == this) Current = null;
        }

        private void OpenFromButton(BaseEventData data)
        {
            if (data is PointerEventData pointer && pointer.button != PointerEventData.InputButton.Left) return;
            TryOpen();
        }

        internal bool TryOpen()
        {
            var ui = UI.UIController.Instance;
            var manager = SingletonBehavior<UIPopupWindowManager>.Instance;
            var events = EventSystem.current;
            if (MenuOverlay.IsOpen || MenuOverlay.LastClosedFrame == Time.frameCount
                || !ui || !ui.isActiveAndEnabled || ui.CurrentUIPhase != UIPhase.Sephirah
                || !manager || !events || HasLibraryDialog || manager.AllCheckOpen()
                || (manager.endingCreditPopup && manager.endingCreditPopup.IsOpened())
                || (manager.endingLogoVideoPopup && manager.endingLogoVideoPopup.IsOpened())
                || (manager.mainTutorialMnager && manager.mainTutorialMnager.IsOpenedTutorialPanel()))
                return false;

            var selected = events.currentSelectedGameObject;
            if (selected && (selected.GetComponentInParent<TMP_InputField>()?.isFocused == true
                || selected.GetComponentInParent<InputField>()?.isFocused == true)) return false;

            // Overlays from other mods can cover the library without changing its UI phase.
            // Use the same hit test for the shortcut that Unity uses for a pointer click.
            if (LibraryModel.Instance.ClearInfo.GetClearCount(2) > 0)
            {
                if (!item || !item.gameObject.activeInHierarchy || !item.selectable.IsInteractable()) return false;
                var target = (RectTransform)item.selectable.transform;
                var raycaster = target.GetComponentInParent<GraphicRaycaster>();
                var center = target.TransformPoint(target.rect.center);
                var position = RectTransformUtility.WorldToScreenPoint(raycaster ? raycaster.eventCamera : null, center);
                var hit = Frontmost(events, position);
                if (!hit || !hit.transform.IsChildOf(item.transform)) return false;
            }
            else
            {
                // Before the archive unlocks, N is still available to other mods on the library map.
                var hit = Frontmost(events, new Vector2(Screen.width * .5f, Screen.height * .5f));
                if (hit)
                {
                    var panel = hit.GetComponentInParent<UIPanel>();
                    if (!(panel is UIMainPanel) && !(panel is UIFloorPanel) && !(panel is UIControlButtonPanel)) return false;
                }
            }

            MenuOverlay.Open();
            return MenuOverlay.IsOpen;
        }

        private static GameObject Frontmost(EventSystem events, Vector2 position)
        {
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = position }, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }
    }

    [HarmonyPatch(typeof(UIPopupWindowManager), "Update")]
    internal static class MenuHotkeyPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix()
        {
            if (MenuOverlay.LastClosedFrame == Time.frameCount) return false;
            if (!Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.F1)) return true;
            if (MenuOverlay.IsOpen)
            {
                if (!MenuLauncher.HasLibraryDialog) MenuOverlay.Close();
                return false;
            }
            var launcher = MenuLauncher.Current;
            return !launcher || !launcher.TryOpen();
        }
    }

    [HarmonyPatch(typeof(UIPopupWindowManager), nameof(UIPopupWindowManager.OnESC))]
    internal static class MenuCancelPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix()
        {
            if (MenuOverlay.LastClosedFrame == Time.frameCount) return false;
            if (!MenuOverlay.IsOpen) return true;
            if (!MenuLauncher.HasLibraryDialog) MenuOverlay.Close();
            return false;
        }
    }
}
