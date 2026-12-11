using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>仕込み用の革砥 / Butcher’s Strop</summary>
    public sealed class BEPAccessories_209 : AccessoryEffect
    {
        private readonly AccessoryActivation bleedingBuff = new AccessoryActivation(1);
        private readonly AccessoryActivation staggerBonus = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                bleedingBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Bleeding, 2, Owner);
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
                (target?.bufListDetail.GetActivatedBuf(KeywordBuf.Bleeding)?.stack ?? 0) >= 2 &&
                staggerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    if (die.Detail == BehaviourDetail.Guard)
                        die.ApplyDiceStatBonus(new DiceStatBonus { guardBreakAdder = 3 });
                    else
                        die.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 3 });
                }
            }
        }
    }
}
