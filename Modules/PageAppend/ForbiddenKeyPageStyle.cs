using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UI;
using UnityEngine;

namespace BEPPageAppend
{
    [HarmonyPatch]
    internal static class ForbiddenKeyPageStyle
    {
        private static readonly MethodInfo Palette = AccessTools.Method(typeof(UIColorManager), nameof(UIColorManager.GetEquipRarityColor));
        private static readonly MethodInfo RarityProperty = AccessTools.PropertyGetter(typeof(BookModel), nameof(BookModel.Rarity));
        private static readonly MethodInfo RarityMethod = AccessTools.Method(typeof(BookModel), nameof(BookModel.GetRarity));
        private static readonly FieldInfo XmlRarity = AccessTools.Field(typeof(BookXmlInfo), nameof(BookXmlInfo.Rarity));
        private static readonly MethodInfo BookColor = AccessTools.Method(typeof(ForbiddenKeyPageStyle), nameof(TintBook));
        private static readonly MethodInfo XmlColor = AccessTools.Method(typeof(ForbiddenKeyPageStyle), nameof(TintDefinition));

        private static Color TintBook(Color native, BookModel book) => TintDefinition(native, book?.ClassInfo);
        private static Color TintDefinition(Color native, BookXmlInfo info) =>
            CoreFusionStore.IsForbidden(info) ? ForbiddenPageStyle.Red : native;

        internal static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(UIOriginEquipPageSlot), "SetColorFrame");
            yield return AccessTools.DeclaredMethod(typeof(UIInvenLeftEquipPageSlot), "SetColorFrame");
            yield return AccessTools.DeclaredMethod(typeof(UISettingInvenEquipPageLeftSlot), "SetColorFrame");
            yield return AccessTools.DeclaredMethod(typeof(UICharacterBookSlot), "SetHighlighted");
            yield return AccessTools.DeclaredMethod(typeof(UIEquipBookSlot), "SetDefaultColor");
            yield return AccessTools.DeclaredMethod(typeof(UIGachaEquipSlot), "SetDefaultColor");
            yield return AccessTools.DeclaredMethod(typeof(UICustomCoreBookInfoPanel), "SetBookContentData");
            yield return AccessTools.DeclaredMethod(typeof(UIEquipPageModelPreviewPanel), "SetData");
            yield return AccessTools.DeclaredMethod(typeof(UIEquipPagePreviewPanel), "SetData");
            yield return AccessTools.DeclaredMethod(typeof(UIEquipPagePreviewPanel), "SetPassiveBookInfoPanel");
            yield return AccessTools.DeclaredMethod(typeof(UIPassiveEquipBookSlot), "SetData");
            yield return AccessTools.DeclaredMethod(typeof(UIPassiveSuccessionEquipBookSlot), "SetData");
            yield return AccessTools.DeclaredMethod(typeof(UIPassiveSuccessionBookSlot), "SetDefaultColor");
            yield return AccessTools.DeclaredMethod(typeof(UIPassiveSuccessionCenterEquipBookSlot), "SetColorByRarity");
            yield return AccessTools.DeclaredMethod(typeof(UIPassiveSuccessionPreviewBookPanel), "SetColorByRarity");
            yield return AccessTools.DeclaredMethod(typeof(UILibrarianInfoPanel), "UpdatePanel");
            yield return AccessTools.DeclaredMethod(typeof(UILibrarianEquipBookInfoPanel), "SetUnitData");
            yield return AccessTools.DeclaredMethod(typeof(UILibrarianEquipDeckPanel), "SetData");
            yield return AccessTools.DeclaredMethod(typeof(UILibrarianInfoInCardPhase), "SetData");
            yield return AccessTools.DeclaredMethod(typeof(UILibrarianInfoInCardPhase), "OnPointerExitEquipPage");
            yield return AccessTools.DeclaredMethod(typeof(UIBattleSettingLibrarianInfoPanel), "SetData");
            yield return AccessTools.DeclaredMethod(typeof(UIBattleSettingLibrarianInfoPanel), "SetEquipPageSlotState");
        }

        // Only the branches that explicitly request a book's rarity color receive
        // the tint. Native highlighting, disabled colors and passive colors use
        // separate paths, even when they are rendered in the same slot or panel.
        [HarmonyPriority(Priority.Last)]
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase original)
        {
            var code = instructions.ToList();
            var result = new List<CodeInstruction>(code.Count + 8);
            var panel = original.DeclaringType;
            var currentBook = panel == typeof(UIPassiveSuccessionCenterEquipBookSlot) || panel == typeof(UIPassiveSuccessionPreviewBookPanel)
                ? AccessTools.PropertyGetter(panel, "CurrentBookModel") : null;
            for (int i = 0; i < code.Count; i++)
            {
                var read = code[i];
                if (i + 1 < code.Count && code[i + 1].Calls(Palette))
                {
                    bool model = read.Calls(RarityProperty) || read.Calls(RarityMethod);
                    if (model || read.LoadsField(XmlRarity))
                    {
                        var item = generator.DeclareLocal(model ? typeof(BookModel) : typeof(BookXmlInfo));
                        result.Add(new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(read).MoveBlocksFrom(read));
                        result.Add(new CodeInstruction(OpCodes.Stloc, item));
                        result.Add(read);
                        result.Add(code[++i]);
                        result.Add(new CodeInstruction(OpCodes.Ldloc, item));
                        result.Add(new CodeInstruction(OpCodes.Call, model ? BookColor : XmlColor));
                        continue;
                    }
                }
                result.Add(read);
                if (currentBook != null && read.Calls(Palette))
                {
                    result.Add(new CodeInstruction(OpCodes.Ldarg_0));
                    result.Add(new CodeInstruction(OpCodes.Call, currentBook));
                    result.Add(new CodeInstruction(OpCodes.Call, BookColor));
                }
            }
            return result;
        }
    }
}
