using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class PageInscription_Ingredients
    {
        private static Func<LorId, bool> isInscribed;

        internal static void Install(Harmony harmony, Assembly host)
        {
            var store = host.GetInscriptionType("CompositionStore");
            var menu = host.GetInscriptionType("MenuWindow");
            var strings = host.GetInscriptionType("L10n");
            var ingredientIssue = AccessTools.DeclaredMethod(store, "IngredientIssue");
            var api = host.GetInscriptionType("PageInscriptionApi");
            isInscribed = (Func<LorId, bool>)AccessTools.DeclaredMethod(api, "IsInscribed", new[] { typeof(LorId) })
                .CreateDelegate(typeof(Func<LorId, bool>));
            harmony.Patch(ingredientIssue, postfix: Handler(nameof(AllowVirtualIngredient)));
            harmony.Patch(AccessTools.DeclaredMethod(store, "GetAvailable"), postfix: Handler(nameof(AddBasicStock)));
            harmony.Patch(AccessTools.DeclaredMethod(store, "ConsumeAndSave"), prefix: Handler(nameof(ChargeOwnedPages)));
            var validate = AccessTools.DeclaredMethod(store, "PairIssue");
            harmony.Patch(validate, transpiler: Handler(nameof(UseIngredientCounts)));
            var cores = host.GetInscriptionType("CoreFusionStore");
            harmony.Patch(AccessTools.DeclaredMethod(cores, "Cards"), postfix: Handler(nameof(PaidLegacyMaterials)));
            harmony.Patch(AccessTools.DeclaredMethod(strings, "Format"), prefix: Handler(nameof(FormatCount)));
            // The duplicate button and its ingredient receipt each read stock inside a LINQ predicate.
            foreach (var closure in menu.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                foreach (var method in AccessTools.GetDeclaredMethods(closure))
                    if (method.Name.StartsWith("<DrawCreatedSelection>") && method.GetParameters().Length == 1 &&
                        method.GetParameters()[0].ParameterType == typeof(KeyValuePair<LorId, int>))
                        harmony.Patch(method, transpiler: Handler(nameof(UseIngredientCounts)));
        }

        private static HarmonyMethod Handler(string name) =>
            new HarmonyMethod(AccessTools.DeclaredMethod(typeof(PageInscription_Ingredients), name));

        private static bool Unlimited(DiceCardXmlInfo page) => page?.Spec != null && !page.isError &&
            page.optionList != null && page.optionList.Contains(CardOption.Basic) &&
            !page.optionList.Contains(CardOption.NoInventory) && !isInscribed(page.id) &&
            ItemXmlDataList.instance.GetBasicCardList()?.Contains(page) == true && PageInscription_Adapter.HasKeyword(page.id);

        private static bool Unlimited(LorId id) => Unlimited(ItemXmlDataList.instance.GetCardItem(id, true));

        private static void AllowVirtualIngredient(DiceCardXmlInfo __0, ref string __result)
        {
            if (__result != null && Unlimited(__0)) __result = null;
        }

        // A Legacy consumes a physical Combat Page. Virtual stock is offered only for
        // combat-page inscription, whose inventory transaction explicitly handles it.
        private static void PaidLegacyMaterials(List<DiceCardXmlInfo> __result) =>
            __result.RemoveAll(Unlimited);

        private static void AddBasicStock(List<DiceCardItemModel> __result)
        {
            var basics = ItemXmlDataList.instance.GetBasicCardList();
            if (basics == null) return;
            var virtualPages = new HashSet<LorId>();
            foreach (var page in basics)
            {
                if (!Unlimited(page) || !virtualPages.Add(page.id)) continue;
                __result.RemoveAll(item => item.GetID() == page.id);
                __result.Add(new DiceCardItemModel(page) { num = int.MaxValue });
            }
        }

        private static void ChargeOwnedPages(ref Dictionary<LorId, int> __0)
        {
            if (__0.Keys.Any(Unlimited))
                __0 = __0.Where(pair => !Unlimited(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        }

        private static int IngredientCount(InventoryModel inventory, LorId id) =>
            Unlimited(id) ? int.MaxValue : inventory.GetCardCount(id);

        private static IEnumerable<CodeInstruction> UseIngredientCounts(IEnumerable<CodeInstruction> instructions)
        {
            var count = AccessTools.DeclaredMethod(typeof(InventoryModel), nameof(InventoryModel.GetCardCount), new[] { typeof(LorId) });
            var ingredientCount = AccessTools.DeclaredMethod(typeof(PageInscription_Ingredients), nameof(IngredientCount));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(count))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = ingredientCount;
                }
                yield return instruction;
            }
        }

        private static void FormatCount(string __0, object[] __1)
        {
            if ((__0 == "UiStock" || __0 == "UiCopyIngredient") && __1?.Length > 0 &&
                __1[__1.Length - 1] is int count && count == int.MaxValue)
                __1[__1.Length - 1] = "∞";
        }
    }
}
