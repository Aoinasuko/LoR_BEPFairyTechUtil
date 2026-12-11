namespace BEPLibraryShop
{
    /// <summary>草食みの携行飼料 / Grazer’s Field Ration</summary>
    public sealed class BEPAccessories_605 : AccessoryEffect
    {
        private readonly AccessoryActivation warpChargeBuff = new AccessoryActivation();

        public override void OnRoundStart()
        {
            if (!warpChargeBuff.TryEnter(Owner, out var activation))
                return;

            using (activation)
            {
                Owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.WarpCharge, 4, Owner);
            }
        }
    }
}
