using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>墨染めの鞘 / Ink-Dark Scabbard</summary>
    public sealed class BEPAccessories_411 : AccessoryEffect
    {
        private readonly AccessoryActivation bleedingBuff = new AccessoryActivation(2);
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                die?.Detail == BehaviourDetail.Slash &&
                bleedingBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Bleeding, 3, Owner);
                }
            }
        }

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            var target = die.TargetDice?.card?.owner ?? die.card?.target;

            if (die.Detail == BehaviourDetail.Slash &&
                (target?.bufListDetail.GetActivatedBuf(KeywordBuf.Bleeding)?.stack ?? 0) >= 3 &&
                damageBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 6 });
                }
            }
        }
    }
}
