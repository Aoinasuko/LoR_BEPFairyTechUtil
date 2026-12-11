using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>鉤の研ぎ石 / Hook Whetstone</summary>
    public sealed class BEPAccessories_104 : AccessoryEffect
    {
        private readonly AccessoryActivation bleedingBuff = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                die?.Detail == BehaviourDetail.Slash &&
                bleedingBuff.TryEnter(Owner, out var activation, chance: 30))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Bleeding, 1, Owner);
                }
            }
        }
    }
}
