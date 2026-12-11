namespace BEPLibraryShop
{
    /// <summary>親指の弾倉ばね / Thumb Magazine Spring</summary>
    public sealed class BEPAccessories_601 : AccessoryEffect
    {
        private readonly AccessoryActivation lightRecovery = new AccessoryActivation(2);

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
