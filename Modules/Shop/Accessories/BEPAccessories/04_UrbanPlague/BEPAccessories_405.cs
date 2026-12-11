using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>黒雲の刀緒 / Kurokumo Sword Knot</summary>
    public sealed class BEPAccessories_405 : AccessoryEffect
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
                    target.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Bleeding, 3, Owner);
                }
            }
        }
    }
}
