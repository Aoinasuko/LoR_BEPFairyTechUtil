namespace BEPLibraryShop
{
    /// <summary>ハナの組紐 / Hana Braid</summary>
    public sealed class BEPAccessories_701 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation();

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.IsParrying() &&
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
