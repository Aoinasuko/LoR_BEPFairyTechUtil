using System;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UI;

namespace BEPSaveBattleFormation
{
    internal static class Feedback
    {
        private static readonly AccessTools.FieldRef<UIAlarmPopup, TextMeshProUGUI> AlarmText =
            typeof(UIAlarmPopup).FieldRefAccess<TextMeshProUGUI>("txt_alarm");

        internal static void Show(string message)
        {
            var popup = UIAlarmPopup.instance;
            popup.SetAlarmText(UIAlarmType.CustomSaveComplete);
            AlarmText(popup).text = message;
        }

        internal static void Confirm(string message, Action confirmed)
        {
            var popup = UIAlarmPopup.instance;
            popup.SetAlarmText(UIAlarmType.DeckApplyAlarm, UIAlarmButtonType.YesNo,
                yes => { if (yes) confirmed(); });
            AlarmText(popup).text = message;
        }
    }
}
