using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>ネズミの包帯 / Rats’ Bandage</summary>
    public sealed class BEPAccessories_106 : AccessoryEffect
    {
        private readonly AccessoryActivation healthRecovery = new AccessoryActivation(1);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Evasion &&
                healthRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.RecoverHP(2);
                }
            }
        }
    }
}
