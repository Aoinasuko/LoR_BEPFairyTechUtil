using System.Collections.Generic;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Banned_Description
    {
        private static readonly Page_NumberedAbilityLabel Header = new Page_NumberedAbilityLabel("禁書|Banned");
        private static string Label => TextDataModel.CurrentLanguage == "jp" ? "[禁書]" : "[Banned]";

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetAbilityDesc))]
        private static class Patch_Printed
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(LorId cardID, ref string __result)
            {
                if (Page_Keywords.IsBanned(cardID))
                    __result = Header.Apply(__result, Label, Page_Keywords.IsGenerated(cardID));
            }
        }

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityDesc), typeof(DiceCardXmlInfo))]
        private static class Patch_Script
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(DiceCardXmlInfo card, List<string> __result)
            {
                if (PageInscription_Adapter.IsBanned(card))
                    Header.Apply(__result, Label, Page_Keywords.IsGenerated(card.id));
            }
        }
    }
}
