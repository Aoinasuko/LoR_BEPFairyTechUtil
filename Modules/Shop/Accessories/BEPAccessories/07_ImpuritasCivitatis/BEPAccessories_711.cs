using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>残響の調律鍵 / Reverberant Tuning Key</summary>
    public sealed class BEPAccessories_711 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(3);
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            var target = die.TargetDice?.card?.owner ?? die.card?.target;

            if ((target?.bufListDetail.GetActivatedBuf(KeywordBuf.Vibrate)?.stack ?? 0) >= 1 &&
                powerBonus.TryEnter(Owner, out var powerBonusActivation))
            {
                using (powerBonusActivation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 3 });
                }
            }

            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit) &&
                (target?.bufListDetail.GetActivatedBuf(KeywordBuf.Vibrate)?.stack ?? 0) >= 4 &&
                damageBonus.TryEnter(Owner, out var damageBonusActivation))
            {
                using (damageBonusActivation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 12 });
                }
            }
        }
    }
}
