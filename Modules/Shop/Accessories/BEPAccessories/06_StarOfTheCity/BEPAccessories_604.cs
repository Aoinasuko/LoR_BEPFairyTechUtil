namespace BEPLibraryShop
{
    /// <summary>煙工房の止め弁 / Smoke Workshop Stopcock</summary>
    public sealed class BEPAccessories_604 : AccessoryEffect
    {
        private readonly AccessoryActivation smokeBuff = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                smokeBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Smoke, 3, Owner);
                }
            }
        }
    }
}
