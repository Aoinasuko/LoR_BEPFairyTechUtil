namespace BEPLibraryShop
{
    /// <summary>請負の伝票 / Job Docket</summary>
    public sealed class BEPAccessories_306 : AccessoryEffect
    {
        private readonly AccessoryActivation lightRecovery = new AccessoryActivation(1);

        public override void OnDiscard(BattleDiceCardModel page)
        {
            if (!lightRecovery.TryEnter(Owner, out var activation))
                return;

            using (activation)
            {
                Owner.cardSlotDetail.RecoverPlayPoint(1);
            }
        }
    }
}
