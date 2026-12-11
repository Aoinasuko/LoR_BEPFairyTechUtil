namespace BEPLibraryShop
{
    /// <summary>煙管の掃除針 / Pipe Pick</summary>
    public sealed class BEPAccessories_503 : AccessoryEffect
    {
        private readonly AccessoryActivation smokeBuff = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                smokeBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Smoke, 2, Owner);
                }
            }
        }
    }
}
