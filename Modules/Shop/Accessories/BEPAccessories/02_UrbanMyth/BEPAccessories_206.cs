using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>街灯の反射板 / Lamplight Reflector</summary>
    public sealed class BEPAccessories_206 : AccessoryEffect
    {
        private readonly AccessoryActivation lightRecovery = new AccessoryActivation(1);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Guard &&
                lightRecovery.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.cardSlotDetail.RecoverPlayPoint(1);
                }
            }
        }
    }
}
