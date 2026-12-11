using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>ガソリン染みの手袋 / Fuel-Soaked Gloves</summary>
    public sealed class BEPAccessories_208 : AccessoryEffect
    {
        private readonly AccessoryActivation burnBuff = new AccessoryActivation(2);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                die?.Detail == BehaviourDetail.Hit &&
                burnBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Burn, 2, Owner);
                }
            }
        }
    }
}
