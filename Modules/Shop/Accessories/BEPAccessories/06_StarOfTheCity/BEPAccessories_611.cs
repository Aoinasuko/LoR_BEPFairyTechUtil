using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>紫の蛇の牙飾り / Violet Fang Pendant</summary>
    public sealed class BEPAccessories_611 : AccessoryEffect
    {
        private readonly AccessoryActivation bleedingBuff = new AccessoryActivation(2);
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                die?.Detail == BehaviourDetail.Penetrate &&
                bleedingBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Bleeding, 5, Owner);
                }
            }
        }

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            var target = die.TargetDice?.card?.owner ?? die.card?.target;

            if (die.Detail == BehaviourDetail.Penetrate &&
                (target?.bufListDetail.GetActivatedBuf(KeywordBuf.Bleeding)?.stack ?? 0) >= 5 &&
                damageBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 10 });
                }
            }
        }
    }
}
