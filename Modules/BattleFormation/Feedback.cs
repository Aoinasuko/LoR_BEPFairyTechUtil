using System;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UI;

namespace BEPSaveBattleFormation
{
    internal static class Feedback
    {
        private static readonly FieldInfo AlarmText = AccessTools.Field(typeof(UIAlarmPopup), "txt_alarm");

        internal static void Show(string message)
        {
            var popup = UIAlarmPopup.instance;
            popup.SetAlarmText(UIAlarmType.CustomSaveComplete);
            ((TextMeshProUGUI)AlarmText.GetValue(popup)).text = message;
        }

        internal static void Confirm(string message, Action confirmed)
        {
            var popup = UIAlarmPopup.instance;
            popup.SetAlarmText(UIAlarmType.DeckApplyAlarm, UIAlarmButtonType.YesNo,
                yes => { if (yes) confirmed(); });
            ((TextMeshProUGUI)AlarmText.GetValue(popup)).text = message;
        }
    }
}
