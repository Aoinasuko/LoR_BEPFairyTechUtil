namespace BEPLibraryShop
{
    /// <summary>裏路地の命綱 / Backstreet Lifeline</summary>
    public sealed class BEPAccessories_110 : AccessoryEffect
    {
        private readonly AccessoryActivation healthRecovery = new AccessoryActivation(1);

        public override int GetMaxHpBonus(UnitDataModel wearer) => 5;

        public override void OnTakeDamage(BattleUnitModel attacker, int damage)
        {
            if (Owner.hp * 100f <= Owner.MaxHp * 50f &&
                healthRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.RecoverHP(2);
                }
            }
        }
    }
}
