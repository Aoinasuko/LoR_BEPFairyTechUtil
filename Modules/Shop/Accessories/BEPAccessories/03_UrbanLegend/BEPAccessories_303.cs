using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>拳を包む布 / Knuckle Wrap</summary>
    public sealed class BEPAccessories_303 : AccessoryEffect
    {
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Hit &&
                damageBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 2 });
                }
            }
        }
    }
}
