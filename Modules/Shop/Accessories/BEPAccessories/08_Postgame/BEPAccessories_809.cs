using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>残響の共鳴箱 / Reverberating Soundbox</summary>
    public sealed class BEPAccessories_809 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerBonus = new AccessoryActivation(1);
        private readonly AccessoryActivation lightRecovery = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            var target = die.TargetDice?.card?.owner ?? die.card?.target;

            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit ||
                 die.Detail == BehaviourDetail.Guard) &&
                (target?.bufListDetail.GetActivatedBuf(KeywordBuf.Vibrate)?.stack ?? 0) >= 3 &&
                staggerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    if (die.Detail == BehaviourDetail.Guard)
                        die.ApplyDiceStatBonus(new DiceStatBonus { guardBreakAdder = 15 });
                    else
                        die.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 15 });
                }
            }
        }

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if ((target?.bufListDetail.GetActivatedBuf(KeywordBuf.Vibrate)?.stack ?? 0) >= 1 &&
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
