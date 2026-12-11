using System;
using System.Collections.Generic;
using System.Linq;

namespace BEPKeywordSet
{
    public static partial class Keyword_Utilities
    {
        /// <summary>Returns the unit's active Reminiscence buff, or null if it has none.</summary>
        public static Recollection_Buff GetReminiscence(BattleUnitModel owner) => Recollection_Runtime.Get(owner);

        /// <summary>Registers this copy to return to the unit's hand after the given number of Scenes.</summary>
        public static void ReturnCard(BattleUnitModel owner, BattleDiceCardModel card, int turn) =>
            Recollection_Runtime.Wait(owner, card, turn);

        /// <summary>Adds a signed number of Scenes to a waiting copy, with a minimum of one Scene remaining.</summary>
        public static void AddTurnReturnCard(BattleUnitModel owner, BattleDiceCardModel card, int turn) =>
            GetReminiscence(owner)?.AdjustWait(card, turn);

        /// <summary>Removes this copy from the draw, in-use, reserved, and discard piles.</summary>
        public static void RemoveFromSourcePiles(BattleAllyCardDetail detail, BattleDiceCardModel card) =>
            Recollection_Runtime.RemoveFromSourcePiles(detail, card);

        /// <summary>Returns the waiting page count under the original Fairy Tech method name.</summary>
        public static int ReturnCardCount(BattleUnitModel owner) => GetRecollectionCount(owner);

        /// <summary>Whether the unit currently has any pages waiting to return.</summary>
        public static bool IsRecollecting(BattleUnitModel unit) => GetRecollectionCount(unit) != 0;

        /// <summary>The number of distinct physical pages currently waiting to return.</summary>
        public static int GetRecollectionCount(BattleUnitModel unit) => GetReminiscence(unit)?.Waiting.Count ?? 0;

        /// <summary>Gets the number of Scenes until this physical page returns from Reminiscence.</summary>
        public static bool TryGetRecollectionRemaining(BattleUnitModel unit, BattleDiceCardModel page, out int scenes)
        {
            scenes = 0;
            var waiting = GetReminiscence(unit)?.Waiting;
            return page != null && waiting != null && waiting.TryGetValue(page, out scenes);
        }

        /// <summary>A snapshot containing the actual waiting cards. Later returns and additions do not change this list.</summary>
        public static IReadOnlyList<BattleDiceCardModel> GetRecollectionPages(BattleUnitModel unit)
        {
            var waiting = GetReminiscence(unit)?.Waiting;
            if (waiting == null || waiting.Count == 0) return Array.Empty<BattleDiceCardModel>();
            return Array.AsReadOnly(waiting.Keys.ToArray());
        }
    }
}
