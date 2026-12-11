using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Coin_BasePowerDescription
    {
        private static readonly Page_NumberedAbilityLabel Header = new Page_NumberedAbilityLabel("基礎威力|Base Power", signed: true);

        internal static bool TryGet(LorId id, out int power)
        {
            var action = Coin_ActionPreview.Current;
            if (action?.card != null && action.card.GetID() == id) return DiceUtilities.TryGetBasePower(action, out power);
            return DieDefinitions.TryGetBasePower(id, out power);
        }

        private static string Label(int power)
        {
            string name = Singleton<BattleEffectTextsXmlList>.Instance.GetEffectTextName("BEPBasePower");
            if (string.IsNullOrEmpty(name)) name = TextDataModel.CurrentLanguage == "jp" ? "基礎威力 X" : "Base Power X";
            return "[" + name.Replace("X", power.ToString(CultureInfo.InvariantCulture)) + "]";
        }

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetAbilityDesc))]
        private static class Patch_Printed
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(LorId cardID, ref string __result)
            {
                if (!string.IsNullOrEmpty(__result) && TryGet(cardID, out int power))
                    __result = Header.Apply(__result, Label(power), false);
            }
        }

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityDesc), typeof(DiceCardXmlInfo))]
        private static class Patch_Script
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(DiceCardXmlInfo card, List<string> __result)
            {
                if (!TryGet(card.id, out int power)) return;
                if (__result.Count == 0)
                {
                    string printed = Singleton<BattleCardDescXmlList>.Instance.GetAbilityDesc(card.id);
                    if (!string.IsNullOrEmpty(printed)) __result.Add(printed);
                }
                Header.Apply(__result, Label(power), false);
            }
        }
    }
}
