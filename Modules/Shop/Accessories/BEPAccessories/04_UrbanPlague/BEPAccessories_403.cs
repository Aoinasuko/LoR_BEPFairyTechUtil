namespace BEPLibraryShop
{
    /// <summary>夜明けの熾火 / Ember of Dawn</summary>
    public sealed class BEPAccessories_403 : AccessoryEffect
    {
        private readonly AccessoryActivation burnBuff = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                burnBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Burn, 2, Owner);
                }
            }
        }
    }
}
