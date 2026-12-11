using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>犬牙の指輪 / Houndstooth Ring</summary>
    public sealed class BEPAccessories_305 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(2);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Hit &&
                die.IsParrying() &&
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
