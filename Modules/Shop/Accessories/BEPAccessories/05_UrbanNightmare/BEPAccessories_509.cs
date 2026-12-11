namespace BEPLibraryShop
{
    /// <summary>次元跳躍の整流器 / Dimensional Rectifier</summary>
    public sealed class BEPAccessories_509 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(3);
        private readonly AccessoryActivation lightRecovery = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if ((Owner.bufListDetail.GetActivatedBuf(KeywordBuf.WarpCharge)?.stack ?? 0) >= 5 &&
                powerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 2 });
                }
            }
        }

        public override void OnUsePage(BattlePlayingCardDataInUnitModel page)
        {
            if ((Owner.bufListDetail.GetActivatedBuf(KeywordBuf.WarpCharge)?.stack ?? 0) >= 5 &&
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
