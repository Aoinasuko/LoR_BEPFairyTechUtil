using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>路地裏の革巻き / Backstreet Grip</summary>
    public sealed class BEPAccessories_101 : AccessoryEffect
    {
        private readonly AccessoryActivation damageBonus = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (die.Detail == BehaviourDetail.Slash &&
                damageBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { dmg = 1 });
                }
            }
        }
    }
}
