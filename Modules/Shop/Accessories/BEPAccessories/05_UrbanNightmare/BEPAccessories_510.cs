namespace BEPLibraryShop
{
    /// <summary>深夜勤務の白い腕章 / White Night-Shift Armband</summary>
    public sealed class BEPAccessories_510 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(2);
        private readonly AccessoryActivation healthRecovery = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (Owner.hp * 100f <= Owner.MaxHp * 50f &&
                powerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 3 });
                }
            }
        }

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (Owner.hp * 100f <= Owner.MaxHp * 25f &&
                healthRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.RecoverHP(5);
                }
            }
        }
    }
}
