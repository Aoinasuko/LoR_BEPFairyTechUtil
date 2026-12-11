using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>街灯の留め金 / Streetlight Clasp</summary>
    public sealed class BEPAccessories_201 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Guard &&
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
