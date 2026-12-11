namespace BEPLibraryShop
{
    /// <summary>ハナの朱印 / Hana Vermilion Seal</summary>
    public sealed class BEPAccessories_710 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(3);
        private readonly AccessoryActivation lightRecovery = new AccessoryActivation(2);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.IsParrying() &&
                Owner.emotionDetail.EmotionLevel >= 2 &&
                powerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 3 });
                }
            }
        }

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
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
