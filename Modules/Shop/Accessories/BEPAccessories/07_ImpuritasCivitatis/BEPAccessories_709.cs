using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>炎の芯金 / Wick of Tempered Steel</summary>
    public sealed class BEPAccessories_709 : AccessoryEffect
    {
        private readonly AccessoryActivation burnBuff = new AccessoryActivation(2);
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                burnBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufThisRoundByEtc(KeywordBuf.Burn, 4, Owner);
                }
            }
        }

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            var target = die.TargetDice?.card?.owner ?? die.card?.target;

            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit) &&
                (target?.bufListDetail.GetActivatedBuf(KeywordBuf.Burn)?.stack ?? 0) >= 5 &&
                damageBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 8 });
                }
            }
        }
    }
}
