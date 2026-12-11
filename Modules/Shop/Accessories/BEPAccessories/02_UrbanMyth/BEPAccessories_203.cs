namespace BEPLibraryShop
{
    /// <summary>くすぶる芯 / Smoldering Wick</summary>
    public sealed class BEPAccessories_203 : AccessoryEffect
    {
        private readonly AccessoryActivation burnBuff = new AccessoryActivation(2);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                burnBuff.TryEnter(Owner, out var activation, chance: 40))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Burn, 1, Owner);
                }
            }
        }
    }
}
