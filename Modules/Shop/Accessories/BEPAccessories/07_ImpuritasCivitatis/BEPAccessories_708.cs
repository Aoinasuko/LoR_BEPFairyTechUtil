using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>人形師の指ぬき / Puppeteer’s Thimble</summary>
    public sealed class BEPAccessories_708 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerBonus = new AccessoryActivation(1);
        private readonly AccessoryActivation staggerRecovery = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Hit &&
                staggerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 10 });
                }
            }
        }

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Guard &&
                staggerRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.breakDetail.RecoverBreak(3);
                }
            }
        }
    }
}
