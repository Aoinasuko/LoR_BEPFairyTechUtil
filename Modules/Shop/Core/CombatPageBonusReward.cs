using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BEPLibraryShop
{
    [HarmonyPatch]
    internal static class CombatPageBonusReward
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(LibraryModel), nameof(LibraryModel.OnClearStage));
            yield return AccessTools.Method(typeof(StageController), "BonusRewardWithPopup");
        }

        private static int AllowedAmount(LorId id, int requested) =>
            Math.Min(requested, CombatPageCapacity.Remaining(id, Singleton<InventoryModel>.Instance.GetCardCount(id)));

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var addCard = AccessTools.Method(typeof(InventoryModel), nameof(InventoryModel.AddCard), new[] { typeof(LorId), typeof(int) });
            int grant = code.FindIndex(i => i.Calls(addCard));
            int stage = grant >= 0 ? code.FindLastIndex(grant, i => i.LoadsConstant(30008)) : -1;
            if (stage < 0 || grant < stage + 7 || !(code[stage + 2].operand is Label skipReward) ||
                (code[stage + 2].opcode != OpCodes.Brfalse && code[stage + 2].opcode != OpCodes.Brfalse_S) ||
                !code[grant - 4].IsStloc() || !code[grant - 2].IsLdloc() || !code[grant - 1].IsLdloc())
                throw new InvalidOperationException("Could not locate the stage 30008 bonus combat page reward.");

            // The grant and its localized message read the same count. For a full
            // inventory, take the native branch that skips only this card reward.
            var loadId = code[grant - 2];
            var loadCount = code[grant - 1];
            var storeCount = code[grant - 4];
            code.InsertRange(grant - 3, new[] {
                new CodeInstruction(loadId.opcode, loadId.operand),
                new CodeInstruction(loadCount.opcode, loadCount.operand),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(CombatPageBonusReward), nameof(AllowedAmount))),
                new CodeInstruction(storeCount.opcode, storeCount.operand),
                new CodeInstruction(loadCount.opcode, loadCount.operand),
                new CodeInstruction(OpCodes.Brfalse, skipReward)
            });
            return code;
        }
    }
}
