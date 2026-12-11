namespace BEPLibraryShop
{
    /// <summary>血染めのカフス / Bloodstained Cuff</summary>
    public sealed class BEPAccessories_805 : AccessoryEffect
    {
        private readonly AccessoryActivation healthRecovery = new AccessoryActivation(2);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if ((target?.bufListDetail.GetActivatedBuf(KeywordBuf.Bleeding)?.stack ?? 0) >= 3 &&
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
