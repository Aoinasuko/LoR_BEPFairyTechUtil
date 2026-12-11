using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>返しの鉤爪 / Barbed Hook</summary>
    public sealed class BEPAccessories_109 : AccessoryEffect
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
                    target.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Bleeding, 2, Owner);
                }
            }
        }
    }
}
