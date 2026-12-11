using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UI;
using UnityEngine;

namespace BEPLibraryShop
{
    [HarmonyPatch]
    internal static class LibraryCardPreviewTiming
    {
        private static int libraryAfterShop;

        internal static void ShopClosed(UI.UIController library) => libraryAfterShop = library.GetInstanceID();

        private static bool UseLibraryClock()
        {
            var library = UI.UIController.Instance;
            return library && library.CurrentUIPhase == UIPhase.Librarian_CardList
                && library.GetInstanceID() == libraryAfterShop && !library.AllCheckOpen()
                && !SingletonBehavior<UIPopupWindowManager>.Instance.AllCheckOpen();
        }

        // Each list calculates its own final scale and interpolation speed. Advance its
        // library reveal once per rendered frame, even if the simulation clock is slow.
        private static float FrameTime() => UseLibraryClock() ? Time.unscaledDeltaTime : Time.deltaTime;
        private static YieldInstruction NextFrame() => UseLibraryClock() ? null : YieldCache.waitFixedUpdate;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (Type type in new[] { typeof(UIInvenCardListScroll), typeof(UIEquipDeckCardList), typeof(UIEquipCardList) })
                yield return AccessTools.EnumeratorMoveNext(AccessTools.DeclaredMethod(type, "RevealDetailSlotProcess"));
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var oldTime = AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime));
            var oldWait = AccessTools.Field(typeof(YieldCache), nameof(YieldCache.waitFixedUpdate));
            var time = AccessTools.Method(typeof(LibraryCardPreviewTiming), nameof(FrameTime));
            var wait = AccessTools.Method(typeof(LibraryCardPreviewTiming), nameof(NextFrame));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(oldTime)) instruction.operand = time;
                else if (instruction.opcode == OpCodes.Ldsfld && Equals(instruction.operand, oldWait))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = wait;
                }
                yield return instruction;
            }
        }
    }
}
