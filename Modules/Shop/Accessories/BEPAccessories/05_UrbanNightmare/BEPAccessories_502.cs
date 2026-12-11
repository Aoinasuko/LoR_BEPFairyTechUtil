using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>人形の手首軸 / Puppet Wrist Axle</summary>
    public sealed class BEPAccessories_502 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Hit &&
                die.card?.card?.GetOriginCost() >= 2 &&
                powerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 2 });
                }
            }
        }
    }
}
