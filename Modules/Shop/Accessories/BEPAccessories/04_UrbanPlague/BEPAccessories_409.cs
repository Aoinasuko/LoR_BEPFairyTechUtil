using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>焔の刻印環 / Ember Signet</summary>
    public sealed class BEPAccessories_409 : AccessoryEffect
    {
        private readonly AccessoryActivation burnBuff = new AccessoryActivation(2);
        private readonly AccessoryActivation staggerBonus = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                burnBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Burn, 2, Owner);
                }
            }
        }

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            var target = die.TargetDice?.card?.owner ?? die.card?.target;

            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit ||
                 die.Detail == BehaviourDetail.Guard) &&
                (target?.bufListDetail.GetActivatedBuf(KeywordBuf.Burn)?.stack ?? 0) >= 3 &&
                staggerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    if (die.Detail == BehaviourDetail.Guard)
                        die.ApplyDiceStatBonus(new DiceStatBonus { guardBreakAdder = 5 });
                    else
                        die.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 5 });
                }
            }
        }
    }
}
