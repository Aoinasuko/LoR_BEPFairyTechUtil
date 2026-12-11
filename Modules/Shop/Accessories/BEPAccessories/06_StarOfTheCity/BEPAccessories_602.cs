namespace BEPLibraryShop
{
    /// <summary>リウの旗紐 / Liu Banner Cord</summary>
    public sealed class BEPAccessories_602 : AccessoryEffect
    {
        private readonly AccessoryActivation burnBuff = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                Owner.emotionDetail.EmotionLevel >= 2 &&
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
