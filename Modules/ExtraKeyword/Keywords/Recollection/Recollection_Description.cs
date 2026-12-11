using System.Collections.Generic;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Recollection_Description
    {
        private static readonly Page_NumberedAbilityLabel Header = new Page_NumberedAbilityLabel("追憶|Reminiscence");

        private static string Label(int wait)
        {
            string name = Singleton<BattleEffectTextsXmlList>.Instance.GetEffectTextName("BEPReturnCardBuff");
            return "[" + name + " " + wait + "]";
        }

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetAbilityDesc))]
        private static class Patch_PrintedDescription
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(LorId cardID, ref string __result)
            {
                // An empty page-level description tells Ruina to use the script's localized text.
                if (string.IsNullOrEmpty(__result) || !Page_Keywords.TryGetRecollectionWait(cardID, out int wait)) return;
                __result = Header.Apply(__result, Label(wait), Page_Keywords.IsGenerated(cardID));
            }
        }

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityDesc), typeof(DiceCardXmlInfo))]
        private static class Patch_ScriptDescription
        {
            [HarmonyAfter("bep.fairytechutil.pageappend")]
            private static void Postfix(DiceCardXmlInfo card, List<string> __result)
            {
                if (!Page_Keywords.TryGetRecollectionWait(card.id, out int wait)) return;
                Header.Apply(__result, Label(wait), Page_Keywords.IsGenerated(card.id));
            }
        }
    }
}
