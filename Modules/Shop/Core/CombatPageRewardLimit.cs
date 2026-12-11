using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace BEPLibraryShop
{
    [HarmonyPatch(typeof(StageController), "EndBattlePhase_invitation")]
    internal static class CombatPageRewardLimit
    {
        [HarmonyPriority(Priority.First)]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var resultCount = AccessTools.Field(typeof(FinalRewardCardInfo), nameof(FinalRewardCardInfo.num));
            var constructor = AccessTools.Constructor(typeof(FinalRewardCardInfo));
            int writeCount = code.FindIndex(i => i.StoresField(resultCount));
            int createResult = writeCount > 0
                ? code.FindLastIndex(writeCount, i => i.opcode == OpCodes.Newobj && Equals(i.operand, constructor))
                : -1;
            if (createResult < 3 || !code[writeCount - 1].IsLdloc() || !code[createResult - 2].IsLdloc() ||
                (code[createResult - 1].opcode != OpCodes.Blt && code[createResult - 1].opcode != OpCodes.Blt_S))
                throw new InvalidOperationException("Could not locate the final combat page reward loop.");

            // Ruina calculates min(reward.num, MaxNum - owned) for the results panel,
            // but its AddCard loop loads the remaining capacity. Use the calculated
            // reward count for both. Keep the native loop, labels and inventory hooks.
            var bound = code[createResult - 2];
            var granted = code[writeCount - 1];
            bound.opcode = granted.opcode;
            bound.operand = granted.operand;
            return code;
        }
    }
}
