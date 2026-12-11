using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>ツヴァイの当て革 / Zwei Guard Patch</summary>
    public sealed class BEPAccessories_301 : AccessoryEffect
    {
        private readonly AccessoryActivation staggerRecovery = new AccessoryActivation(1);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Guard &&
                staggerRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.breakDetail.RecoverBreak(2);
                }
            }
        }
    }
}
