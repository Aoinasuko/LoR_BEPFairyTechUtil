using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>護衛の肩章 / Escort’s Epaulet</summary>
    public sealed class BEPAccessories_307 : AccessoryEffect
    {
        private readonly AccessoryActivation protectionBuff = new AccessoryActivation(1);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Guard &&
                protectionBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Protection, 2, Owner);
                }
            }
        }
    }
}
