using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UI;
using UnityEngine;

namespace BEPLibraryShop
{
    internal sealed class ShopSaleConfirmation : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<UIAlarmPopup, TextMeshProUGUI> AlarmText =
            AccessTools.FieldRefAccess<UIAlarmPopup, TextMeshProUGUI>("txt_alarm");
        private static readonly AccessTools.FieldRef<UIAlarmPopup, UICustomSelectable> NoButton =
            AccessTools.FieldRefAccess<UIAlarmPopup, UICustomSelectable>("noButton");
        private static readonly AccessTools.FieldRef<UIAlarmPopup, ConfirmEvent> Callback =
            AccessTools.FieldRefAccess<UIAlarmPopup, ConfirmEvent>("_confirmEvent");
        private static ShopSaleConfirmation active;
        private ConfirmEvent nativeCallback;
        private Action<bool> finished;
        private bool inButton, yesButton;
        internal bool Pending => finished != null;

        internal bool Show(string text, Action<bool> onResult)
        {
            var popup = UIAlarmPopup.instance;
            if (!popup || popup.IsOpened() || active != null) return false;
            finished = onResult;
            active = this;
            nativeCallback = result => Finish(result && inButton && yesButton);
            try
            {
                popup.SetAlarmText(UIAlarmType.PassiveSuccessionChange, UIAlarmButtonType.YesNo, nativeCallback);
                AlarmText(popup).text = text;
                UIControlManager.Instance.SelectSelectableForcely(NoButton(popup));
                return true;
            }
            catch
            {
                Cancel();
                throw;
            }
        }

        internal void Cancel()
        {
            if (!Pending) return;
            var popup = UIAlarmPopup.instance;
            bool ours = popup && Callback(popup) == nativeCallback;
            Finish(false);
            if (ours && popup.IsOpened()) popup.Close();
        }

        private void Finish(bool confirmed)
        {
            var callback = finished;
            if (callback == null) return;
            active = null;
            finished = null;
            var popup = UIAlarmPopup.instance;
            if (popup && Callback(popup) == nativeCallback) Callback(popup) = null;
            nativeCallback = null;
            callback(confirmed);
        }

        private void OnDisable() => Cancel();

        // The game's generic close button also supplies true. Only its actual Yes button may sell.
        [HarmonyPatch]
        private static class AnswerButton
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIAlarmPopup), nameof(UIAlarmPopup.OnYesButton));
                yield return AccessTools.Method(typeof(UIAlarmPopup), nameof(UIAlarmPopup.OnNoButton));
                yield return AccessTools.Method(typeof(UIAlarmPopup), nameof(UIAlarmPopup.ButtonClose));
            }

            private static void Prefix(UIAlarmPopup __instance, MethodBase __originalMethod, out ShopSaleConfirmation __state)
            {
                __state = active;
                if (__state == null || !__instance.IsOpened() || Callback(__instance) != __state.nativeCallback) return;
                __state.inButton = true;
                __state.yesButton = __originalMethod.Name == nameof(UIAlarmPopup.OnYesButton);
            }

            private static void Finalizer(UIAlarmPopup __instance, ShopSaleConfirmation __state)
            {
                if (__state == null) return;
                __state.inButton = __state.yesButton = false;
                if (!__instance.IsOpened()) __state.Finish(false);
            }
        }

        [HarmonyPatch(typeof(UIAlarmPopup), nameof(UIAlarmPopup.Close))]
        private static class ClosedOutsideButton
        {
            private static void Postfix()
            {
                if (active != null && !active.inButton) active.Finish(false);
            }
        }

        [HarmonyPatch(typeof(UICustomSelectable), nameof(UICustomSelectable.OnCancel))]
        private static class ControllerCancel
        {
            private static bool Prefix(UICustomSelectable __instance)
            {
                if (active == null) return true;
                var popup = UIAlarmPopup.instance;
                if (__instance != popup.YesButton && __instance != NoButton(popup)) return true;
                popup.OnNoButton();
                return false;
            }
        }
    }
}
