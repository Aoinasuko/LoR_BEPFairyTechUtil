using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPPageAppend
{
    internal static partial class ExtendedAttributionUI
    {
        // Change the view at the editor's call sites. Other systems, including the
        // save routine and the normal attribution validator, keep seeing real books.
        [HarmonyPatch]
        private static class EditorData
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.SetData));
                yield return AccessTools.Method(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.SetDataOnly));
                yield return AccessTools.Method(typeof(UIPassiveSuccessionPopup), nameof(UIPassiveSuccessionPopup.SetLeftEquipBooks));
                yield return AccessTools.Method(typeof(UIPassiveSuccessionBookListPanel), nameof(UIPassiveSuccessionBookListPanel.ApplyFilter));
                yield return AccessTools.Method(typeof(UIPassiveSuccessionBookListPanel), "SetBooksData");
                yield return AccessTools.Method(typeof(UIPassiveSuccessionCenterPassiveSlot), nameof(UIPassiveSuccessionCenterPassiveSlot.SetData));
            }

            [HarmonyPriority(Priority.Last)]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var calls = new Dictionary<MethodInfo, MethodInfo>
                {
                    { AccessTools.Method(typeof(BookModel), nameof(BookModel.GetEquipedBookList)), View(nameof(DisplayDonors)) },
                    { AccessTools.Method(typeof(BookInventoryModel), nameof(BookInventoryModel.GetBookList_PassiveEquip)), View(nameof(AvailableDonors)) },
                    { AccessTools.Method(typeof(BookModel), nameof(BookModel.CanToGivePassiveBook)), View(nameof(AvailableInRightList)) },
                    { AccessTools.Method(typeof(BookModel), nameof(BookModel.GetPassiveModelList)), View(nameof(DisplayPassives)) },
                    { AccessTools.Method(typeof(BookModel), nameof(BookModel.CanSuccessionPassive)), View(nameof(CanSelectInCenter)) }
                };
                var result = new List<CodeInstruction>(instructions);
                foreach (var instruction in result)
                {
                    if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                        instruction.operand is MethodInfo original && calls.TryGetValue(original, out var replacement))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = replacement;
                    }
                }
                return result;
            }

            private static MethodInfo View(string name) => AccessTools.DeclaredMethod(typeof(ExtendedAttributionUI), name);
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionSlot), nameof(UIPassiveSuccessionSlot.SetColorByRarity))]
        private static class LeftFrame
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(UIPassiveSuccessionSlot __instance, Image ___Frame)
            {
                if (Draft != null && !__instance.isEmpty && __instance.passivemodel?.IsReceivedSuccessionPassive == true)
                    ___Frame.CrossFadeColor(ExtendedAttributionStyle.FrameColor, 0f, true, true);
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionSlot), nameof(UIPassiveSuccessionSlot.SetDataModel))]
        private static class BindLeftFrame
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(bool __result, PassiveModel passive, Image ___Frame)
            {
                if (__result && Draft != null && passive.IsReceivedSuccessionPassive)
                    ___Frame.CrossFadeColor(ExtendedAttributionStyle.FrameColor, 0f, true, true);
            }
        }

        [HarmonyPatch(typeof(UIPassiveSuccessionCenterPassiveSlot), nameof(UIPassiveSuccessionCenterPassiveSlot.SetData))]
        private static class CenterFrame
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(UIPassiveSuccessionCenterPassiveSlot __instance, PassiveModel passive,
                Image ___img_Frame, Image ___img_UsingFrameGlow)
            {
                // These native images use property colors for rarity and an independent
                // renderer tint for selection. Reset the tint whenever a row is recycled.
                var selected = Draft != null && passive != null && Draft.IsSelected(__instance.CurrentBookModel, passive.originpassive.id);
                var color = selected ? ExtendedAttributionStyle.FrameColor : Color.white;
                ___img_Frame.canvasRenderer.SetColor(color);
                ___img_UsingFrameGlow.canvasRenderer.SetColor(color);
            }
        }
    }
}
