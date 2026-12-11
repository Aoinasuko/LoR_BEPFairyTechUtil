using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>鋼鉄兄弟の蓄電器 / Brotherhood Capacitor</summary>
    public sealed class BEPAccessories_111 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerBonus = new AccessoryActivation(1);
        private readonly AccessoryActivation paralysisBuff = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Hit &&
                staggerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 4 });
                }
            }
        }

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                die?.Detail == BehaviourDetail.Hit &&
                paralysisBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Paralysis, 1, Owner);
                }
            }
        }
    }
}
