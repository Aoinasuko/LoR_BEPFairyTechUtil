using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>肉詰めパイの焼き型 / Meat Pie Tin</summary>
    public sealed class BEPAccessories_211 : AccessoryEffect
    {
        private readonly AccessoryActivation healthRecovery = new AccessoryActivation(2);
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if ((target?.bufListDetail.GetActivatedBuf(KeywordBuf.Bleeding)?.stack ?? 0) >= 1 &&
                healthRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.RecoverHP(3);
                }
            }
        }

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            var target = die.TargetDice?.card?.owner ?? die.card?.target;

            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit) &&
                (target?.bufListDetail.GetActivatedBuf(KeywordBuf.Bleeding)?.stack ?? 0) >= 3 &&
                damageBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 4 });
                }
            }
        }
    }
}
