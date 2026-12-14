using HarmonyLib;
using UI;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PackageChecks")]

namespace BEPFTU.SwapLibrarian
{
    public sealed class Entry : ModInitializer
    {
        private const string PackageId = "bep.fairytechutil.swaplibrarian";

        public override void OnInitializeMod()
        {
            if (!Harmony.HasAnyPatches(PackageId))
                new Harmony(PackageId).PatchAll(typeof(Entry).Assembly);
        }
    }

    [HarmonyPatch(typeof(UILibrarianCharacterListPanel), nameof(UILibrarianCharacterListPanel.OnUpdatePhase))]
    internal static class RosterPatch
    {
        private static void Postfix(UILibrarianCharacterListPanel __instance)
        {
            if (!__instance.GetComponent<SwapDrag>()) __instance.gameObject.AddComponent<SwapDrag>();
        }
    }

    // The native equipment screens go back on mouse-down. Defer that action until
    // release only when the user pressed on a swappable assistant.
    [HarmonyPatch(typeof(UILibrarianInfoPanel), nameof(UILibrarianInfoPanel.Update))]
    internal static class RightClickPatch
    {
        private static bool Prefix() => !Input.GetMouseButtonDown(1) ||
            !SwapDrag.Current || !SwapDrag.Current.TryPress(Input.mousePosition);
    }

    [HarmonyPatch(typeof(UIPopupWindowManager), nameof(UIPopupWindowManager.OnESC))]
    internal static class EscapePatch
    {
        private static bool Prefix() => !SwapDrag.Current || !SwapDrag.Current.Cancel();
    }
}
