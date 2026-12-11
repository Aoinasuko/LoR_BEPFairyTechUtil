namespace BEPLibraryShop
{
    /// <summary>人狼の踵鉄 / Wolf’s Heel Iron</summary>
    public sealed class BEPAccessories_803 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerRecovery = new AccessoryActivation(2);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (!staggerRecovery.TryEnter(Owner, out var activation))
                return;

            using (activation)
            {
                Owner.breakDetail.RecoverBreak(3);
            }
        }
    }
}
