using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPLibraryShop
{
    [HarmonyPatch]
    internal static class CombatPageBonusReward
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return typeof(LibraryModel).Method(nameof(LibraryModel.OnClearStage));
            yield return typeof(StageController).Method("BonusRewardWithPopup");
        }

        private static int AllowedAmount(LorId id, int requested) =>
            Math.Min(requested, CombatPageCapacity.Remaining(id, Singleton<InventoryModel>.Instance.GetCardCount(id)));

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var code = instructions.ToList();
            var addCard = typeof(InventoryModel).Method(nameof(InventoryModel.AddCard), new[] { typeof(LorId), typeof(int) });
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
                new CodeInstruction(OpCodes.Call, typeof(CombatPageBonusReward).Method(nameof(AllowedAmount))),
                new CodeInstruction(storeCount.opcode, storeCount.operand),
                new CodeInstruction(loadCount.opcode, loadCount.operand),
                new CodeInstruction(OpCodes.Brfalse, skipReward)
            });
            if (__originalMethod.DeclaringType == typeof(StageController))
            {
                // Feed the PP line into the native book popup's final display check.
                // Preserve both its other lines and every branch into that check.
                var joinLines = typeof(string).Method(nameof(string.Join), new[] { typeof(string), typeof(IEnumerable<string>) });
                int join = code.FindLastIndex(i => i.Calls(joinLines));
                if (join < 4 || !code[join - 4].IsLdloc() || !code[join - 1].IsLdloc() ||
                    (code[join - 3].opcode != OpCodes.Brfalse && code[join - 3].opcode != OpCodes.Brfalse_S))
                    throw new InvalidOperationException("Could not locate the invitation reward popup.");
                var lines = code[join - 1];
                code.InsertRange(join - 3, new[] {
                    new CodeInstruction(lines.opcode, lines.operand),
                    new CodeInstruction(OpCodes.Call, typeof(ReceptionPoints).Method(nameof(ReceptionPoints.AppendNotification)))
                });
            }
            return code;
        }
    }
}
