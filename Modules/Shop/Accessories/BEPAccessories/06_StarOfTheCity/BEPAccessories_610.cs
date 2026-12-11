using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>四群の蓄電背嚢 / Fourth Pack Capacitor</summary>
    public sealed class BEPAccessories_610 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(3);
        private readonly AccessoryActivation staggerBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if ((Owner.bufListDetail.GetActivatedBuf(KeywordBuf.WarpCharge)?.stack ?? 0) >= 8 &&
                powerBonus.TryEnter(Owner, out var powerBonusActivation))
            {
                using (powerBonusActivation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 3 });
                }
            }

            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit ||
                 die.Detail == BehaviourDetail.Guard) &&
                (Owner.bufListDetail.GetActivatedBuf(KeywordBuf.WarpCharge)?.stack ?? 0) >= 10 &&
                staggerBonus.TryEnter(Owner, out var staggerBonusActivation))
            {
                using (staggerBonusActivation)
                {
                    if (die.Detail == BehaviourDetail.Guard)
                        die.ApplyDiceStatBonus(new DiceStatBonus { guardBreakAdder = 8 });
                    else
                        die.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 8 });
                }
            }
        }
    }
}
