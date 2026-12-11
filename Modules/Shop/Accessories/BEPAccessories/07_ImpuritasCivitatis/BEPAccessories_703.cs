using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>残像の靴金 / Afterimage Heel Plate</summary>
    public sealed class BEPAccessories_703 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerRecovery = new AccessoryActivation(2);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Evasion &&
                staggerRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.breakDetail.RecoverBreak(3);
                }
            }
        }
    }
}
