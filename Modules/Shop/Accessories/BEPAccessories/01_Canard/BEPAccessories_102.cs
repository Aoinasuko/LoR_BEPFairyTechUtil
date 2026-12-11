using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>見習いの靴紐 / Rookie’s Laces</summary>
    public sealed class BEPAccessories_102 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Evasion &&
                powerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 1 });
                }
            }
        }
    }
}
