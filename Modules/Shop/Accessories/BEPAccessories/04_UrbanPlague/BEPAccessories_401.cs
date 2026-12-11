using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>照準器の小ねじ / Sight Adjustment Screw</summary>
    public sealed class BEPAccessories_401 : AccessoryEffect
    {
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit) &&
                die.card?.card?.GetSpec()?.Ranged == CardRange.Far &&
                damageBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 2 });
                }
            }
        }
    }
}
