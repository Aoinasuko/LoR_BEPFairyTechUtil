namespace BEPLibraryShop
{
    /// <summary>奥歯の小銭入れ / Molar Coin Purse</summary>
    public sealed class BEPAccessories_302 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerRecovery = new AccessoryActivation(1);

        public override void OnUsePage(BattlePlayingCardDataInUnitModel page)
        {
            if (page.card?.GetOriginCost() <= 1 &&
                staggerRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.breakDetail.RecoverBreak(2);
                }
            }
        }
    }
}
