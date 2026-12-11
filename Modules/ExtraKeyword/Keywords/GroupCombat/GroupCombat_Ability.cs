using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class GroupCombat_Ability
    {
        private static readonly Page_NumberedAbilityLabel Header = new Page_NumberedAbilityLabel("対群|Group Combat");

        internal static int Count(BattleDiceCardModel page) => page == null ? 0 : Page_Keywords.GetGroupCombatCount(page.GetID());

        private static string Label(int count) => (TextDataModel.CurrentLanguage == "jp" ? "[対群 " : "[Group Combat ") +
            count.ToString(CultureInfo.InvariantCulture) + "]";

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetAbilityDesc))]
        private static class Patch_Printed
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(LorId cardID, ref string __result)
            {
                int count = Page_Keywords.GetGroupCombatCount(cardID);
                if (count > 0 && !string.IsNullOrEmpty(__result))
                    __result = Header.Apply(__result, Label(count), Page_Keywords.IsGenerated(cardID));
            }
        }

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityDesc), typeof(DiceCardXmlInfo))]
        private static class Patch_Script
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(DiceCardXmlInfo card, List<string> __result)
            {
                int count = PageInscription_Adapter.GroupCount(card);
                if (count <= 0) return;
                if (__result.Count == 0)
                {
                    string printed = Singleton<BattleCardDescXmlList>.Instance.GetAbilityDesc(card.id);
                    if (!string.IsNullOrEmpty(printed)) __result.Add(printed);
                }
                Header.Apply(__result, Label(count), Page_Keywords.IsGenerated(card.id));
            }
        }
    }
}
