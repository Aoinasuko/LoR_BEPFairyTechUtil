using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>調理台の布巾 / Cook’s Towel</summary>
    public sealed class BEPAccessories_202 : AccessoryEffect
    {
        private readonly AccessoryActivation healthRecovery = new AccessoryActivation(2);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Penetrate &&
                healthRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.RecoverHP(1);
                }
            }
        }
    }
}
