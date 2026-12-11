namespace BEPLibraryShop
{
    /// <summary>指揮台の拍子木 / Conductor’s Clapper</summary>
    public sealed class BEPAccessories_802 : AccessoryEffect
    {
        private readonly AccessoryActivation quicknessBuff = new AccessoryActivation();

        public override void OnRoundStart()
        {
            if (!quicknessBuff.TryEnter(Owner, out var activation))
                return;

            using (activation)
            {
                Owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Quickness, 2, Owner);
            }
        }
    }
}
