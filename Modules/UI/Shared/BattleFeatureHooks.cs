using System;
using System.Collections.Generic;
using DeviceOfHermes;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class BattleFeatureHooks
    {
        internal static bool HandsEnabled;
        internal static IDiceApi Dice;
        internal static Func<DiceCardXmlInfo, List<DiceBehaviour>, List<string>> InscribedKeywords;
        internal const string RecollectionId = "bep.keywordset:recollection";
        internal static Func<BattleDiceCardModel, bool> IsReserved = card => false;
        internal static Func<BattleDiceCardModel, int> GroupTargetLimit = card => 0;
        internal static Func<BattlePlayingCardDataInUnitModel, List<BattlePlayingCardDataInUnitModel.SubTarget>, bool> SetGroupTargets;
        internal static Func<BattleUnitModel, BattleDiceCardModel, int?> Remaining = (unit, card) => null;
        internal static Action<BattleUnitModel, BattleDiceCardModel, int> Wait;
        internal static Func<LorId, int> WaitTurns = id => 1;
        internal static Action<BattleUnitModel, BattleDiceCardModel> ForgetWaiting;
        internal static Action<BattleUnitModel> Advance;
        internal static Func<BattleUnitModel, BattleDiceCardModel, string> GetHandId = (unit, card) => null;
        internal static Func<BattleDiceCardModel, bool> CanChoose = card => true;
        internal static Func<BattleUnitModel, BattleDiceCardModel, bool> CanIncinerate = (unit, card) => true;
        internal static Func<BattleUnitModel, BattleDiceCardModel, bool> Remove = (unit, card) => false;
        internal static Func<BattleUnitModel, BattleDiceCardModel, bool> StoreWaiting = StoreOutsideHand;
        internal static Func<BattleUnitModel, BattleDiceCardModel, bool> ReturnWaiting = ReturnToHand;
        internal static Func<BattleUnitModel, LorId, string, BattleDiceCardModel> AddNew = (unit, id, hand) => null;
        internal static Func<BattleUnitModel, BattleDiceCardModel, string, bool> Move = (unit, card, hand) => false;
        internal static Func<BattleUnitModel, BattleUnitModel, BattleKeepedCardDataInUnitModel> CreateDefense = (unit, attacker) => null;
        internal static Action<BattlePlayingCardDataInUnitModel, BattlePlayingCardDataInUnitModel> BeginClashCard;
        internal static Action<BattlePlayingCardDataInUnitModel> OrderReserve;

        internal static void RemoveFromSourcePiles(BattleAllyCardDetail cards, BattleDiceCardModel page)
        {
            DeckExtension.Deck(cards).RemoveAll(other => other == page);
            DeckExtension.Uses(cards).RemoveAll(other => other == page);
            DeckExtension.Reserved(cards).RemoveAll(other => other == page);
            DeckExtension.Discard(cards).RemoveAll(other => other == page);
        }

        private static bool StoreOutsideHand(BattleUnitModel unit, BattleDiceCardModel page)
        {
            var deck = unit.allyCardDetail;
            DeckExtension.Hand(deck).RemoveAll(other => other == page);
            RemoveFromSourcePiles(deck, page);
            ExtendedHand_CardPiles.UseOrdinaryPiles(unit, page);
            return true;
        }

        private static bool ReturnToHand(BattleUnitModel unit, BattleDiceCardModel page)
        {
            unit.allyCardDetail.AddCardToHand(page);
            return DeckExtension.Hand(unit.allyCardDetail).Contains(page);
        }
    }
}
