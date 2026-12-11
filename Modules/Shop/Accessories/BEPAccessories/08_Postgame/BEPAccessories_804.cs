namespace BEPLibraryShop
{
    /// <summary>泣く子の燃えさし / Cinder of the Crying Children</summary>
    public sealed class BEPAccessories_804 : AccessoryEffect
    {
        private readonly AccessoryActivation burnBuff = new AccessoryActivation(2);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                burnBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Burn, 3, Owner);
                }
            }
        }
    }
}
