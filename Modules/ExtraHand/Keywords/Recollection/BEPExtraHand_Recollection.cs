namespace BEPKeywordSet
{
    /// <summary>The waiting hand of pages that will return after their Reminiscence countdown.</summary>
    public sealed class BEPExtraHand_Recollection : BEPExtraHand_Base
    {
        public override void OnRoundStart()
        {
            if (HandId == ExtendedHand_Catalog.RecollectionId)
                BattleFeatureHooks.Advance?.Invoke(Owner);
        }

        public override void OnDrawPage(BattleDiceCardModel page, ExtendedHand_PageVisual visual)
        {
            if (BattleFeatureHooks.Remaining(Owner, page) is int remaining)
                visual.Number = remaining;
        }
    }
}
