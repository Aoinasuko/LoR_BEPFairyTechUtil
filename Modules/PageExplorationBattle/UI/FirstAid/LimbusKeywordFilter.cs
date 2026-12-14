using System;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using UI;
using Debug = UnityEngine.Debug;

namespace BEPFTU.PageExplorationBattle
{
    // RedFrogBufUtil can register its OnOpen postfix after our mod initializer.
    // Look it up when entering the library and isolate only the key-page filter.
    internal static class LimbusKeywordFilter
    {
        private const string Hook = "LimbusBufManager.PatchMethod_LimbusBuf+UIEquipPageInventoryPanel_OnOpen";
        private const string Manager = "LimbusBufManager.UILimbusKeywordManager";
        private const string Group = "LimbusBufManager.UILimbusBufKeywordFilterGroup";
        private static WeakReference<UIEquipPageInventoryPanel> failedPanel;

        internal static void Install()
        {
            var open = AccessTools.DeclaredMethod(typeof(UIEquipPageInventoryPanel), nameof(UIEquipPageInventoryPanel.OnOpen));
            var patches = Harmony.GetPatchInfo(open);
            if (patches != null) Install(new Harmony(Entry.PatchId), patches);
        }

        internal static void Install(Harmony harmony, Patches patches)
        {
            foreach (var patch in patches.Postfixes)
            {
                try
                {
                    var hook = patch.PatchMethod?.DeclaringType;
                    if (hook?.FullName != Hook) continue;
                    var type = hook.Assembly.GetType(Manager);
                    if (type == null) continue;
                    var init = AccessTools.DeclaredMethod(type, "FilterInitUI", new[] { typeof(UIEquipPageInventoryPanel) });
                    if (init == null || Harmony.GetPatchInfo(init)?.Owners.Contains(harmony.Id) == true) continue;
                    harmony.Patch(init, prefix: new HarmonyMethod(typeof(LimbusKeywordFilter), nameof(Prefix)),
                        finalizer: new HarmonyMethod(typeof(LimbusKeywordFilter), nameof(Finalizer)));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[BEPFTU.PageExplorationBattle] Could not patch RedFrogBufUtil: " + e);
                }
            }
        }

        // Do not create a second partial set of filter controls on the same panel.
        private static bool Prefix(UIEquipPageInventoryPanel __0) =>
            !Exploration.Active || failedPanel == null || !failedPanel.TryGetTarget(out var panel) ||
            !ReferenceEquals(panel, __0);

        // Let the remaining OnOpen callbacks and the game's OnUpdatePhase run.
        // The latter populates both the key-page list and the librarian details.
        private static Exception Finalizer(UIEquipPageInventoryPanel __0, Exception __exception)
        {
            if (!Exploration.Active || !(__exception is ArgumentOutOfRangeException)) return __exception;
            var trace = new StackTrace(__exception, false);
            for (int i = 0; i < trace.FrameCount; i++)
            {
                var method = trace.GetFrame(i).GetMethod();
                if (method?.DeclaringType?.FullName != Group || method.Name != "SetData") continue;
                failedPanel = new WeakReference<UIEquipPageInventoryPanel>(__0);
                Debug.LogWarning("[BEPFTU.PageExplorationBattle] Skipping RedFrogBufUtil keyword filter on this panel: " + __exception);
                return null;
            }
            return __exception;
        }
    }
}
