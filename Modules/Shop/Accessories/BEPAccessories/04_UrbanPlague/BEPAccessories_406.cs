namespace BEPLibraryShop
{
    /// <summary>楽師の音叉 / Musician’s Tuning Fork</summary>
    public sealed class BEPAccessories_406 : AccessoryEffect
    {
        private readonly AccessoryActivation weakBuff = new AccessoryActivation(2);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                weakBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Weak, 1, Owner);
                }
            }
        }
    }
}
