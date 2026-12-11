namespace BEPLibraryShop
{
    /// <summary>四卦の結び目 / Fourfold Knot</summary>
    public sealed class BEPAccessories_706 : AccessoryEffect
    {
        private readonly AccessoryActivation enduranceBuff = new AccessoryActivation();
        private readonly AccessoryActivation strengthBuff = new AccessoryActivation();

        public override void OnRoundStart()
        {
            if (Singleton<StageController>.Instance.RoundTurn % 2 == 0 &&
                enduranceBuff.TryEnter(Owner, out var enduranceBuffActivation))
            {
                using (enduranceBuffActivation)
                {
                    Owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Endurance, 2, Owner);
                }
            }

            if (Singleton<StageController>.Instance.RoundTurn % 2 == 0 &&
                strengthBuff.TryEnter(Owner, out var strengthBuffActivation))
            {
                using (strengthBuffActivation)
                {
                    Owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Strength, 2, Owner);
                }
            }
        }
    }
}
