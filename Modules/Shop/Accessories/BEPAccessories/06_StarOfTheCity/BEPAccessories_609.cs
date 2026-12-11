namespace BEPLibraryShop
{
    /// <summary>感情を綴る飾緒 / Cord of Fervor</summary>
    public sealed class BEPAccessories_609 : AccessoryEffect
    {
        private readonly AccessoryActivation strengthBuff = new AccessoryActivation();
        private readonly AccessoryActivation burnBuff = new AccessoryActivation(2);

        public override void OnRoundStart()
        {
            if (Owner.emotionDetail.EmotionLevel >= 3 &&
                strengthBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Strength, 2, Owner);
                }
            }
        }

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                Owner.emotionDetail.EmotionLevel >= 3 &&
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
