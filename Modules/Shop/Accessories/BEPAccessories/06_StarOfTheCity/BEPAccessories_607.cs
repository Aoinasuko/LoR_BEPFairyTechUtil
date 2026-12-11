using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>蛇の鍔 / Serpent Guard</summary>
    public sealed class BEPAccessories_607 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(2);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Guard &&
                die.IsParrying() &&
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
