using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Evolution_Description
    {
        private static readonly Page_NumberedAbilityLabel Header = new Page_NumberedAbilityLabel("進化|Evolution", hasTarget: true);

        private static string Label(Page_Keywords.Evolution_Definition evolution)
        {
            bool japanese = TextDataModel.CurrentLanguage == "jp";
            var destination = ItemXmlDataList.instance.GetCardItem(evolution.Target, true);
            string name = destination != null && !destination.isError ? destination.Name : null;
            if (string.IsNullOrEmpty(name)) name = evolution.Target.id.ToString(CultureInfo.InvariantCulture);
            return (japanese ? "[進化 " : "[Evolution ") + evolution.Uses.ToString(CultureInfo.InvariantCulture) +
                (japanese ? " : " : ": ") + name + "]";
        }

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetAbilityDesc))]
        private static class Patch_Printed
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(LorId cardID, ref string __result)
            {
                if (string.IsNullOrEmpty(__result)) return;
                var evolution = Page_Keywords.GetEvolution(cardID);
                if (evolution != null)
                    __result = Header.Apply(__result, Label(evolution), Page_Keywords.IsGenerated(cardID));
            }
        }

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityDesc), typeof(DiceCardXmlInfo))]
        private static class Patch_Script
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(DiceCardXmlInfo card, List<string> __result)
            {
                var evolution = PageInscription_Adapter.EvolutionOf(card);
                if (evolution != null)
                    Header.Apply(__result, Label(evolution), Page_Keywords.IsGenerated(card.id));
            }
        }
    }
}
