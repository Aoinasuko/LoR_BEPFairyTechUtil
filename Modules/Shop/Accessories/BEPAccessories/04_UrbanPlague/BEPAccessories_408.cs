using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>終止符の照星 / Full-Stop Front Sight</summary>
    public sealed class BEPAccessories_408 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(2);
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.card?.card?.GetSpec()?.Ranged == CardRange.Far &&
                powerBonus.TryEnter(Owner, out var powerBonusActivation))
            {
                using (powerBonusActivation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 2 });
                }
            }

            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit) &&
                die.card?.card?.GetSpec()?.Ranged == CardRange.Far &&
                damageBonus.TryEnter(Owner, out var damageBonusActivation))
            {
                using (damageBonusActivation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 3 });
                }
            }
        }
    }
}
