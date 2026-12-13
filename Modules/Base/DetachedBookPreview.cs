using System;
using DeviceOfHermes.Boot;
using HarmonyLib;
using UI;
using UnityEngine;

namespace BEPFTU.Base
{
    // Hermes caches one tag widget on the first panel it sees. A disposable
    // shop or fusion preview must neither own it nor update the library's tags.
    internal sealed class DetachedBookPreview : MonoBehaviour
    {
        internal static void Mark(UIEquipPagePreviewPanel panel)
        {
            panel.gameObject.AddComponent<DetachedBookPreview>();
            var inheritedTag = panel.transform.Find("[Rect]Content/[DoH]BookTag");
            if (inheritedTag) inheritedTag.gameObject.SetActive(false);
        }

        internal static void Install()
        {
            var patch = typeof(HermesInitializer).Assembly.GetType("DeviceOfHermes.UI.BookTagUI+PatchOnSetData");
            if (patch == null) return;
            var update = AccessTools.DeclaredMethod(patch, "Finalizer",
                new[] { typeof(Exception), typeof(UIEquipPagePreviewPanel), typeof(BookModel) });
            if (update?.ReturnType == typeof(Exception))
                new Harmony(ModPaths.PackageId + ".bookpreview").Patch(update,
                    prefix: new HarmonyMethod(typeof(DetachedBookPreview), nameof(SkipDetached)));
        }

        private static bool SkipDetached(Exception __0, UIEquipPagePreviewPanel __1, ref Exception __result)
        {
            if (!__1.GetComponent<DetachedBookPreview>()) return true;
            __result = __0;
            return false;
        }
    }
}
