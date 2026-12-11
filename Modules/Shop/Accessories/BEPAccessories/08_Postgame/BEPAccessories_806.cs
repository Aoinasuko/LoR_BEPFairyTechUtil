namespace BEPLibraryShop
{
    /// <summary>歯車仕掛けの留め針 / Clockwork Brooch</summary>
    public sealed class BEPAccessories_806 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(3);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            var target = die.TargetDice?.card?.owner ?? die.card?.target;

            if ((target?.bufListDetail.GetActivatedBuf(KeywordBuf.Smoke)?.stack ?? 0) >= 5 &&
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
