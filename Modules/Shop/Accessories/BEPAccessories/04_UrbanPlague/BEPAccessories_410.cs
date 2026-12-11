using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>楔の槍穂飾り / Wedged Spear Pennon</summary>
    public sealed class BEPAccessories_410 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(3);
        private readonly AccessoryActivation lightRecovery = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Penetrate &&
                powerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 2 });
                }
            }
        }

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Penetrate &&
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
