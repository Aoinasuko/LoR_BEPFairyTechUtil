using System.Linq;
using DeviceOfHermes;
using HarmonyLib;
using UI;

namespace BEPPageAppend
{
    /// <summary>Entry points used by the ExtraMenu button definitions.</summary>
    public static class ExMenuActions
    {
        internal static FontType MenuFontType { get; private set; }

        internal static FontType FontTypeOf(UITextDataLoader loader)
        {
            return (FontType)typeof(UITextDataLoader).Field("fontType").GetValue(loader);
        }

        public static bool IsAvailable()
        {
            return Entry.ModDirectory != null && UI.UIController.Instance.CurrentUIPhase == UIPhase.Sephirah &&
                LibraryModel.Instance.ClearInfo.GetClearCount(2) > 0 && !MenuWindow.IsOpen && !CoreFusionWindow.IsOpen;
        }

        public static void OpenInscription()
        {
            if (!IsAvailable()) return;
            MenuWindow.Open(MenuFont());
        }

        public static void OpenCoreFusion()
        {
            if (IsAvailable()) CoreFusionWindow.Open(MenuFont());
        }

        private static TMPro.TMP_FontAsset MenuFont()
        {
            var panel = UI.UIController.Instance.GetUIPanel(UIPanelType.ControlButton);
            var archive = panel.GetComponentsInChildren<UIMenuItem>(true)
                .First(item => item.TapState == UIMainMenuTap.Story);
            MenuFontType = FontTypeOf(archive.text.GetComponent<UITextDataLoader>());
            return archive.text.font;
        }
    }

    [HarmonyPatch(typeof(UIPopupWindowManager), "OnESC")]
    internal static class MenuEscapePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(UIPopupWindowManager __instance)
        {
            if ((!MenuWindow.IsOpen && !CoreFusionWindow.IsOpen) || __instance.AllCheckOpen() ||
                UI.UIController.Instance.AllCheckOpen()) return true;
            if (CoreFusionWindow.IsOpen) CoreFusionWindow.HandleEscape();
            else MenuWindow.HandleEscape();
            return false;
        }
    }
}
