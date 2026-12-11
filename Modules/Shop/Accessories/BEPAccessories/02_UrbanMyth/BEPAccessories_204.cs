namespace BEPLibraryShop
{
    /// <summary>資料綴じ / Case File Binder</summary>
    public sealed class BEPAccessories_204 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerRecovery = new AccessoryActivation(1);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (!staggerRecovery.TryEnter(Owner, out var activation))
                return;

            using (activation)
            {
                Owner.breakDetail.RecoverBreak(2);
            }
        }
    }
}
