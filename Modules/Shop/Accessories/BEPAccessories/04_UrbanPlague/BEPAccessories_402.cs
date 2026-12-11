using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>楔の石突 / Spear Ferrule</summary>
    public sealed class BEPAccessories_402 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(2);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Penetrate &&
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
