using System.Collections.Generic;
using HarmonyLib;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class Banned_Deck
    {
        private static bool ContainsBannedPages(List<DiceCardXmlInfo> cards, int required)
        {
            foreach (var card in cards)
            {
                if (card == null || !Page_Keywords.IsBanned(card.id)) continue;
                required--;
                if (required == 0) return true;
            }
            return false;
        }

        [HarmonyPatch(typeof(DeckModel), nameof(DeckModel.AddCardFromInventory))]
        private static class Patch_Add
        {
            private static bool Prefix(DeckModel __instance, LorId cardId, ref CardEquipState __result)
            {
                if (!Page_Keywords.IsBanned(cardId)) return true;
                var deck = __instance.GetCardList_nocopy();
                if (deck.Count >= DeckModel.maxDeckCount || !ContainsBannedPages(deck, 1)) return true;

                __result = CardEquipState.OverCardLimit;
                return false;
            }
        }

        [HarmonyPatch(typeof(UIInvenCardSlot), nameof(UIInvenCardSlot.SetSlotState))]
        private static class Patch_InventorySlot
        {
            private static void Postfix(UIInvenCardSlot __instance, ref UIINVENCARD_STATE ___slotState,
                GameObject ___deckLimitRoot, TextMeshProUGUI ___txt_deckLimit)
            {
                if (___slotState != UIINVENCARD_STATE.None || !Page_Keywords.IsBanned(__instance.CardModel.GetID()))
                    return;
                var book = UI.UIController.Instance.CurrentUnit.bookItem;
                if (!ContainsBannedPages(book.GetCardListFromCurrentDeck(), 1)) return;

                ___slotState = UIINVENCARD_STATE.LimitedDeck;
                ___deckLimitRoot.SetActive(true);
                ___txt_deckLimit.text = Singleton<BattleEffectTextsXmlList>.Instance.GetEffectTextName("BEPBanned") + " 1/1";
                __instance.SetGrayScale(true);
            }
        }

        [HarmonyPatch(typeof(UIDeckInfoPopup), nameof(UIDeckInfoPopup.OnclickApplyDeckButton))]
        private static class Patch_ApplyPreset
        {
            private static bool Prefix(DeckSlotModel ___curDeckSlot)
            {
                var preset = ___curDeckSlot.Deck.GetCardList_nocopy();
                if (!ContainsBannedPages(preset, 2)) return true;

                // The game's confirmation callback empties the equipped deck before adding the preset.
                UIAlarmPopup.instance.SetAlarmText(Singleton<BattleEffectTextsXmlList>.Instance.GetEffectTextDesc("BEPBanned"));
                return false;
            }
        }
    }
}
