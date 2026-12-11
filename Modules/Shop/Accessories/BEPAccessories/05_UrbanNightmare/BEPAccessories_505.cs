namespace BEPLibraryShop
{
    /// <summary>列車の予備端子 / Train Car Contact</summary>
    public sealed class BEPAccessories_505 : AccessoryEffect
    {
        private readonly AccessoryActivation warpChargeBuff = new AccessoryActivation(2);

        public override void OnUsePage(BattlePlayingCardDataInUnitModel page)
        {
            if (!warpChargeBuff.TryEnter(Owner, out var activation))
                return;

            using (activation)
            {
                Owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.WarpCharge, 2, Owner);
            }
        }
    }
}
