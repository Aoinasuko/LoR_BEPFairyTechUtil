namespace BEPLibraryShop
{
    /// <summary>黒い沈黙の手首帯 / Black Silence Wristband</summary>
    public sealed class BEPAccessories_801 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(2);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.card?.card?.GetOriginCost() >= 3 &&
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
