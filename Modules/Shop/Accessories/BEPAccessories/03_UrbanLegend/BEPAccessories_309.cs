using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>野犬の首輪 / Stray Dog Collar</summary>
    public sealed class BEPAccessories_309 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Hit &&
                die.card?.card?.GetOriginCost() >= 2 &&
                staggerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 6 });
                }
            }
        }
    }
}
