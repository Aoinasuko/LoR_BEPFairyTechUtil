using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>骨断ちの柄 / Bonecleaver Hilt</summary>
    public sealed class BEPAccessories_207 : AccessoryEffect
    {
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            var target = die.TargetDice?.card?.owner ?? die.card?.target;

            if (die.Detail == BehaviourDetail.Hit &&
                (target?.bufListDetail.GetActivatedBuf(KeywordBuf.Bleeding)?.stack ?? 0) >= 1 &&
                damageBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 3 });
                }
            }
        }
    }
}
