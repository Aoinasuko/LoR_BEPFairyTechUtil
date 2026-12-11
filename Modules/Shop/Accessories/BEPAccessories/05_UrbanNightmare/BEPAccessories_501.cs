namespace BEPLibraryShop
{
    /// <summary>シ協会の止血帯 / Shi Tourniquet</summary>
    public sealed class BEPAccessories_501 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(3);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (Owner.hp * 100f <= Owner.MaxHp * 50f &&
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
