namespace BEPKeywordSet
{
    internal static class BattleHandSelection
    {
        internal static void ReleaseTargeting(BattleUnitCardsInHandUI hand)
        {
            // Finish the native targeting interaction before the card widget is reused.
            // The same right-click path removes the arrow, the selected-page panel and dice blocks.
            hand.CancelCardSelection();
            var ui = SingletonBehavior<BattleManagerUI>.Instance;
            var info = Singleton<StageController>.Instance.AllyFormationDirection == Direction.LEFT
                ? ui.ui_unitInformation : ui.ui_unitInformationPlayer;
            info.ReleaseSelectedCard();
            info.CloseUnitInformation(forcehide: false);
            hand.UnblockOtherUnitsDice();
        }
    }
}
