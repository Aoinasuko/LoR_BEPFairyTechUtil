namespace BEPKeywordSet
{
    public static partial class Keyword_Utilities
    {
        /// <summary>Creates a copy directly in the named hand. Returns the new page, or null if it could not be added.</summary>
        public static BattleDiceCardModel AddToExtendedHand(BattleUnitModel owner, LorId pageId, string handId) =>
            BattleFeatureHooks.AddNew(owner, pageId, handId);

        /// <summary>Places the physical copy in the named hand, preserving its state. Adding it to the same hand again is idempotent.</summary>
        public static bool AddToExtendedHand(BattleUnitModel owner, BattleDiceCardModel page, string handId) =>
            BattleFeatureHooks.Move(owner, page, handId);
    }
}
