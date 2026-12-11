namespace BEPLibraryShop
{
    /// <summary>懐の切り札 / Ace in the Sleeve</summary>
    public sealed class BEPAccessories_308 : AccessoryEffect
    {
        private readonly AccessoryActivation pageDraw = new AccessoryActivation(1);
        private readonly AccessoryActivation staggerRecovery = new AccessoryActivation(1);

        public override void OnDiscard(BattleDiceCardModel page)
        {
            if (pageDraw.TryEnter(Owner, out var pageDrawActivation))
            {
                using (pageDrawActivation)
                {
                    Owner.allyCardDetail.DrawCards(1);
                }
            }

            if (staggerRecovery.TryEnter(Owner, out var staggerRecoveryActivation))
            {
                using (staggerRecoveryActivation)
                {
                    Owner.breakDetail.RecoverBreak(3);
                }
            }
        }
    }
}
