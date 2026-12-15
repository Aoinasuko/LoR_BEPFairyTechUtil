using System.Collections.Generic;
using System.Reflection.Emit;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPLibraryShop
{
    [HarmonyPatch(typeof(LibraryFloorModel), nameof(LibraryFloorModel.FeedBook))]
    internal static class CombatPageFeedLimit
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var body = new List<CodeInstruction>(instructions);
            var hasLimit = typeof(BookDropResult).Field(nameof(BookDropResult.hasLimit));
            // Keep the game's inventory-plus-equipped count and the book's drop-box bookkeeping.
            for (int i = 0; i + 4 < body.Count; i++)
            {
                if (body[i].LoadsConstant(150) &&
                    (body[i + 1].opcode == OpCodes.Blt_S || body[i + 1].opcode == OpCodes.Blt) &&
                    body[i + 3].LoadsConstant(1) && body[i + 4].StoresField(hasLimit))
                {
                    body[i].opcode = OpCodes.Ldc_I4;
                    body[i].operand = CombatPageCapacity.DefaultLimit;
                    break;
                }
            }
            return body;
        }
    }
}
