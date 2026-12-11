namespace BEPLibraryShop
{
    /// <summary>杖の絶縁輪 / Cane Insulating Ring</summary>
    public sealed class BEPAccessories_603 : AccessoryEffect
    {
        private readonly AccessoryActivation warpChargeBuff = new AccessoryActivation(1);

        public override void OnUsePage(BattlePlayingCardDataInUnitModel page)
        {
            if (page.card?.GetOriginCost() <= 1 &&
                warpChargeBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.WarpCharge, 3, Owner);
                }
            }
        }
    }
}
