using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>赤い霧の手甲 / Red Mist Gauntlet</summary>
    public sealed class BEPAccessories_608 : AccessoryEffect
    {
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if ((die.Detail == BehaviourDetail.Slash ||
                 die.Detail == BehaviourDetail.Penetrate ||
                 die.Detail == BehaviourDetail.Hit) &&
                die.card?.card?.GetOriginCost() >= 3 &&
                damageBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 10 });
                }
            }
        }
    }
}
