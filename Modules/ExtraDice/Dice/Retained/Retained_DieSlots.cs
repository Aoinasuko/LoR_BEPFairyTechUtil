using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BEPKeywordSet
{
    // The action queue can grow past the number of dice drawn on screen. Most
    // native views already cap their loops. These two animations do not.
    [HarmonyPatch]
    internal static class Retained_DieSlots
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(BattleUnitDiceActionUI), nameof(BattleUnitDiceActionUI.UpdateDiceAnimation));
            yield return AccessTools.Method(typeof(BattleFocusActionUI_Info), "ResetDice");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            bool focus = __originalMethod.DeclaringType == typeof(BattleFocusActionUI_Info);
            var count = AccessTools.PropertyGetter(focus ? typeof(List<BattleDiceBehavior>) : typeof(List<BattleDiceBehaviourUI>), "Count");
            var pools = focus ? new[] { nameof(BattleFocusActionUI_Info.diceList) } :
                new[] { "_remainDiceList", "_remainDiceAnimSlotList" };
            var min = AccessTools.Method(typeof(Math), nameof(Math.Min), new[] { typeof(int), typeof(int) });
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (!instruction.Calls(count)) continue;
                foreach (var pool in pools)
                {
                    var field = AccessTools.Field(__originalMethod.DeclaringType, pool);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld, field);
                    yield return new CodeInstruction(OpCodes.Callvirt, AccessTools.PropertyGetter(field.FieldType, "Count"));
                    if (!focus)
                    {
                        // Slot zero displays the current roll; queued dice start at slot one.
                        yield return new CodeInstruction(OpCodes.Ldc_I4_1);
                        yield return new CodeInstruction(OpCodes.Sub);
                    }
                    yield return new CodeInstruction(OpCodes.Call, min);
                }
            }
        }

        [HarmonyPatch(typeof(BattleFocusActionUI_Info), nameof(BattleFocusActionUI_Info.StartActionAnimation))]
        private static class Patch_AdvanceFocusPreview
        {
            // This animation only scrolls the row of preview slots. The current die has its own slot.
            private static bool Prefix(BattleFocusActionUI_Info __instance, int ___curDiceIdx) =>
                ___curDiceIdx < __instance.diceList.Count;
        }
    }
}
