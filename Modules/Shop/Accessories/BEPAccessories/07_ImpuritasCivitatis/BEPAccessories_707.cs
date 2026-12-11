using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>肉切り人の鉄串 / Carver’s Skewer</summary>
    public sealed class BEPAccessories_707 : AccessoryEffect
    {
        private readonly AccessoryActivation bleedingBuff = new AccessoryActivation(2);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                die?.Detail == BehaviourDetail.Slash &&
                bleedingBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Bleeding, 4, Owner);
                }
            }
        }
    }
}
