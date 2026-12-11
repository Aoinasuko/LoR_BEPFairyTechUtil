using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Incineration_Description
    {
        private static readonly Page_NumberedAbilityLabel Header = new Page_NumberedAbilityLabel("焼却|Incineration", keepTriggerGroups: true);

        private static string Label(int cost)
        {
            string name = Singleton<BattleEffectTextsXmlList>.Instance.GetEffectTextName("BEPIncineration");
            if (string.IsNullOrEmpty(name)) name = TextDataModel.CurrentLanguage == "jp" ? "焼却" : "Incineration";
            return "[" + name + " " + cost.ToString(CultureInfo.InvariantCulture) + "]";
        }

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetAbilityDesc))]
        private static class Patch_Printed
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(LorId cardID, ref string __result)
            {
                if (!string.IsNullOrEmpty(__result) && Page_Keywords.TryGetIncinerationCost(cardID, out int cost))
                    __result = Header.Apply(__result, Label(cost), Page_Keywords.IsGenerated(cardID));
            }
        }

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityDesc), typeof(DiceCardXmlInfo))]
        private static class Patch_Script
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(DiceCardXmlInfo card, List<string> __result)
            {
                if (PageInscription_Adapter.TryGetIncinerationCost(card, out int cost))
                    Header.Apply(__result, Label(cost), Page_Keywords.IsGenerated(card.id));
            }
        }
    }
}
