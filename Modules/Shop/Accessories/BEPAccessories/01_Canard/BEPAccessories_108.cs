namespace BEPLibraryShop
{
    /// <summary>先達の腕章 / Veteran’s Armband</summary>
    public sealed class BEPAccessories_108 : AccessoryEffect
    {
        private readonly AccessoryActivation strengthBuff = new AccessoryActivation(1);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (!strengthBuff.TryEnter(Owner, out var activation))
                return;

            using (activation)
            {
                Owner.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Strength, 1, Owner);
            }
        }
    }
}
