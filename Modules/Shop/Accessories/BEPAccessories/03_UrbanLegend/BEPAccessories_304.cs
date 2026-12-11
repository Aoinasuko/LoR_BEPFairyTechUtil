using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>夜警の笛 / Night Watch Whistle</summary>
    public sealed class BEPAccessories_304 : AccessoryEffect
    {
        private readonly AccessoryActivation quicknessBuff = new AccessoryActivation(1);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Guard &&
                quicknessBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Quickness, 1, Owner);
                }
            }
        }
    }
}
