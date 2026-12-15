using System;
using System.Collections.Generic;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;

namespace BEPPageAppend
{
    // Keep the game's modal, navigation, sounds and localized fonts. Restore the
    // buttons before that same popup is reused for the actual Apply confirmation.
    internal static class AttributionChoice
    {
        private static readonly AccessTools.FieldRef<UIAlarmPopup, TextMeshProUGUI> Message =
            typeof(UIAlarmPopup).FieldRefAccess<TextMeshProUGUI>("txt_alarm");
        private static readonly AccessTools.FieldRef<UIAlarmPopup, UICustomSelectable> Second =
            typeof(UIAlarmPopup).FieldRefAccess<UICustomSelectable>("noButton");
        private static readonly List<Action> RestoreLabels = new List<Action>();
        private static readonly List<Action> RefreshLabels = new List<Action>();
        private static bool choosing;

        internal static void Show(int limit, Action<bool> selected)
        {
            var popup = UIAlarmPopup.instance;
            popup.SetAlarmText(UIAlarmType.PassiveSuccessionChange, UIAlarmButtonType.YesNo, normal => selected(normal));
            choosing = true;
            var message = Message(popup);
            RefreshLabels.Add(() => message.text = L10n.Get("AttrChooseMode") + "\n" + L10n.Format("AttrHint", limit));
            SetLabel(popup.YesButton, message, "AttrNormal");
            SetLabel(Second(popup), message, "AttrExtended");
            RefreshLanguage();
            L10n.LanguageChanged += RefreshLanguage;
        }

        private static void RefreshLanguage()
        {
            foreach (var update in RefreshLabels) update();
        }

        private static void SetLabel(UICustomSelectable button, TextMeshProUGUI template, string key)
        {
            var labels = button.GetComponentsInChildren<TextMeshProUGUI>(true);
            if (labels.Length == 0)
            {
                var root = new GameObject("Attribution mode", typeof(RectTransform));
                root.transform.SetParent(button.transform, false);
                var label = root.AddComponent<TextMeshProUGUI>();
                var rect = label.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                label.raycastTarget = false;
                label.font = template.font;
                label.fontSize = template.fontSize;
                label.color = template.color;
                label.alpha = 1f;
                label.alignment = TextAlignmentOptions.Center;
                labels = new[] { label };
                RestoreLabels.Add(() => { root.SetActive(false); UnityEngine.Object.Destroy(root); });
            }
            foreach (var label in labels)
            {
                var previous = label.text;
                // The reveal animation enables additional labels later. Their Start
                // and OnEnable both reload the stock Yes/No text from this key.
                var loader = label.GetComponent<UITextDataLoader>();
                string previousKey = loader?.key;
                if (loader != null) loader.key = "";
                float size = label.fontSize, min = label.fontSizeMin, max = label.fontSizeMax;
                bool auto = label.enableAutoSizing, wrap = label.enableWordWrapping;
                RestoreLabels.Add(() =>
                {
                    label.enableAutoSizing = auto;
                    label.enableWordWrapping = wrap;
                    label.fontSizeMin = min;
                    label.fontSizeMax = max;
                    label.fontSize = size;
                    label.text = previous;
                    if (loader != null) { loader.key = previousKey; loader.SetText(); }
                });
                label.fontSizeMax = size;
                label.fontSizeMin = Mathf.Min(14f, size);
                label.enableAutoSizing = true;
                label.enableWordWrapping = false;
                RefreshLabels.Add(() => label.text = L10n.Get(key));
            }
        }

        [HarmonyPatch(typeof(UIAlarmPopup), nameof(UIAlarmPopup.Close))]
        private static class Restore
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix()
            {
                if (!choosing) return;
                choosing = false;
                L10n.LanguageChanged -= RefreshLanguage;
                RefreshLabels.Clear();
                foreach (var restore in RestoreLabels) restore();
                RestoreLabels.Clear();
            }
        }

        [HarmonyPatch(typeof(UIPopupWindowManager), nameof(UIPopupWindowManager.OnESC))]
        private static class CancelWithEscape
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix()
            {
                if (!choosing) return true;
                UIAlarmPopup.instance.Close();
                return false;
            }
        }

        [HarmonyPatch(typeof(UICustomSelectable), nameof(UICustomSelectable.OnCancel))]
        private static class CancelWithController
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(UICustomSelectable __instance)
            {
                if (!choosing) return true;
                var popup = UIAlarmPopup.instance;
                if (__instance != popup.YesButton && __instance != Second(popup)) return true;
                popup.Close();
                return false;
            }
        }
    }
}
