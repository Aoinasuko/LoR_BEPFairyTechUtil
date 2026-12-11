using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using LOR_DiceSystem;
using UI;
using UnityEngine;

namespace BEPKeywordSet
{
    [HarmonyPatch]
    internal static class Banned_Appearance
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(UIOriginCardSlot), nameof(UIOriginCardSlot.SetData));
            yield return AccessTools.DeclaredMethod(typeof(UIEgoCardSlot), nameof(UIEgoCardSlot.SetData));
            yield return AccessTools.DeclaredMethod(typeof(UIDetailEgoCardSlot), nameof(UIDetailEgoCardSlot.SetData));
            yield return AccessTools.DeclaredMethod(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard));
            yield return AccessTools.DeclaredMethod(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetEgoCardForPopup));
        }

        // Replace the cached palette at binding time. Native hover, lock, cost changes
        // and pooled-slot resets then all use their usual rendering paths.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            bool battle = __originalMethod.DeclaringType == typeof(BattleDiceCardUI);
            var slotType = battle ? typeof(BattleDiceCardUI) : typeof(UIOriginCardSlot);
            var frame = AccessTools.DeclaredField(slotType, "colorFrame");
            var glow = AccessTools.DeclaredField(slotType, "colorLineardodge");
            var getPage = AccessTools.DeclaredMethod(typeof(Banned_Appearance), battle ? nameof(BattlePage) : nameof(LibraryPage));
            var apply = AccessTools.DeclaredMethod(typeof(Banned_Appearance), nameof(ApplyPalette));
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (instruction.opcode != OpCodes.Stfld || !Equals(instruction.operand, glow)) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, getPage);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldflda, frame);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldflda, glow);
                yield return new CodeInstruction(OpCodes.Call, apply);
            }
        }

        private static DiceCardXmlInfo LibraryPage(UIOriginCardSlot slot) => slot.CardModel?.ClassInfo;
        private static DiceCardXmlInfo BattlePage(BattleDiceCardUI slot) => slot.CardModel?.XmlData;

        private static void ApplyPalette(DiceCardXmlInfo page, ref Color frame, ref Color glow)
        {
            if (!PageInscription_Adapter.IsBanned(page)) return;
            frame = new Color(1f, 77f / 255f, 77f / 255f, frame.a);
            glow = new Color(1f, 42f / 255f, 42f / 255f, glow.a);
        }

        [HarmonyPatch(typeof(UIOriginCardSlot), nameof(UIOriginCardSlot.SetGrayScale))]
        private static class Patch_DisabledFrame
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var gray = AccessTools.PropertyGetter(typeof(Color), nameof(Color.gray));
                var dim = AccessTools.DeclaredMethod(typeof(Patch_DisabledFrame), nameof(DimColor));
                foreach (var instruction in instructions)
                {
                    yield return instruction;
                    if (!instruction.Calls(gray)) continue;
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, dim);
                }
            }

            private static Color DimColor(Color gray, UIOriginCardSlot slot) =>
                PageInscription_Adapter.IsBanned(LibraryPage(slot)) ? new Color(0.65f, 0.30f, 0.30f, gray.a) : gray;
        }
    }
}
