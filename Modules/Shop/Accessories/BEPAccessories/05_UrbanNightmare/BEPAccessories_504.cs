namespace BEPLibraryShop
{
    /// <summary>掃除屋の濾過布 / Sweeper Filter Cloth</summary>
    public sealed class BEPAccessories_504 : AccessoryEffect
    {
        private readonly AccessoryActivation healthRecovery = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (!healthRecovery.TryEnter(Owner, out var activation))
                return;

            using (activation)
            {
                Owner.RecoverHP(2);
            }
        }
    }
}
