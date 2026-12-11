using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>操り手の糸巻き / Puppeteer’s Bobbin</summary>
    public sealed class BEPAccessories_808 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerBonus = new AccessoryActivation(1);
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(2);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Hit &&
                staggerBonus.TryEnter(Owner, out var staggerBonusActivation))
            {
                using (staggerBonusActivation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 12 });
                }
            }

            if (die.Detail == BehaviourDetail.Guard &&
                powerBonus.TryEnter(Owner, out var powerBonusActivation))
            {
                using (powerBonusActivation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 2 });
                }
            }
        }
    }
}
