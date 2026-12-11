namespace BEPLibraryShop
{
    /// <summary>歯車の給油瓶 / Gear Oil Flask</summary>
    public sealed class BEPAccessories_705 : AccessoryEffect
    {
        private readonly AccessoryActivation smokeBuff = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                smokeBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Smoke, 4, Owner);
                }
            }
        }
    }
}
