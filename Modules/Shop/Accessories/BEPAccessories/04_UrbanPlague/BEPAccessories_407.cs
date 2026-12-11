using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>仕立屋の縫い針 / Tailor’s Needle</summary>
    public sealed class BEPAccessories_407 : AccessoryEffect
    {
        private readonly AccessoryActivation healthRecovery = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Penetrate &&
                healthRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.RecoverHP(3);
                }
            }
        }
    }
}
