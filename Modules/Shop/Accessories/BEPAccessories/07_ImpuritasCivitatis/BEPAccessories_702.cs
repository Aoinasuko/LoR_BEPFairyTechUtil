namespace BEPLibraryShop
{
    /// <summary>四卦の護符入れ / Trigram Pouch</summary>
    public sealed class BEPAccessories_702 : AccessoryEffect
    {
        private readonly AccessoryActivation lightRecovery = new AccessoryActivation(1);

        public override void OnUsePage(BattlePlayingCardDataInUnitModel page)
        {
            if (page.card?.GetOriginCost() >= 3 &&
                lightRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.cardSlotDetail.RecoverPlayPoint(1);
                }
            }
        }
    }
}
