using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>南部支部の盾章 / Southern Branch Shield</summary>
    public sealed class BEPAccessories_310 : AccessoryEffect
    {
        private readonly AccessoryActivation damageReduction = new AccessoryActivation(2);
        private readonly AccessoryActivation enduranceBuff = new AccessoryActivation(1);

        public override int ModifyIncomingAttack(BattleUnitModel attacker, int damage)
        {
            if (!damageReduction.TryEnter(Owner, out var activation))
                return damage;

            using (activation)
            {
                return System.Math.Max(0, damage - 4);
            }
        }

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Guard &&
                enduranceBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Endurance, 2, Owner);
                }
            }
        }
    }
}
