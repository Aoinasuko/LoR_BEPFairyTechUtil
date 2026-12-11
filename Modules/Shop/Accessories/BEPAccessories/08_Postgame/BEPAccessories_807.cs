namespace BEPLibraryShop
{
    /// <summary>道化の曲芸玉 / Clown’s Juggling Ball</summary>
    public sealed class BEPAccessories_807 : AccessoryEffect
    {
        private readonly AccessoryActivation pageDraw = new AccessoryActivation(2);
        private readonly AccessoryActivation staggerRecovery = new AccessoryActivation(1);

        public override void OnClashLose(BattleDiceBehavior die, BattleUnitModel target)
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
