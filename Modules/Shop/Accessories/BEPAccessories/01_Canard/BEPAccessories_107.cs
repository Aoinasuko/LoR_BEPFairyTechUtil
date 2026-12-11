using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>替えの銅線 / Spare Copper Wire</summary>
    public sealed class BEPAccessories_107 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Hit &&
                staggerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 3 });
                }
            }
        }
    }
}
