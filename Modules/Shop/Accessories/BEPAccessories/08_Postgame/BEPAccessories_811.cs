using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>終演の契約印 / Finale Contract Seal</summary>
    public sealed class BEPAccessories_811 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(3);
        private readonly AccessoryActivation staggerBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.card?.card?.GetOriginCost() >= 3 &&
                Owner.emotionDetail.EmotionLevel >= 3 &&
                powerBonus.TryEnter(Owner, out var powerBonusActivation))
            {
                using (powerBonusActivation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 4 });
                }
            }

            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit ||
                 die.Detail == BehaviourDetail.Guard) &&
                die.card?.card?.GetOriginCost() >= 3 &&
                Owner.emotionDetail.EmotionLevel >= 4 &&
                staggerBonus.TryEnter(Owner, out var staggerBonusActivation))
            {
                using (staggerBonusActivation)
                {
                    if (die.Detail == BehaviourDetail.Guard)
                        die.ApplyDiceStatBonus(new DiceStatBonus { guardBreakAdder = 24 });
                    else
                        die.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 24 });
                }
            }
        }
    }
}
