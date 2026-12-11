using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>香炉の吸い口 / Censer Mouthpiece</summary>
    public sealed class BEPAccessories_508 : AccessoryEffect
    {
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(2);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            var target = die.TargetDice?.card?.owner ?? die.card?.target;

            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit) &&
                (target?.bufListDetail.GetActivatedBuf(KeywordBuf.Smoke)?.stack ?? 0) >= 4 &&
                damageBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 6 });
                }
            }
        }
    }
}
