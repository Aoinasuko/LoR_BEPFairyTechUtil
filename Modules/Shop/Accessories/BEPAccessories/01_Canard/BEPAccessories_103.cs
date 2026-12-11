namespace BEPLibraryShop
{
    /// <summary>鉄皮の継ぎ板 / Ironhide Patch</summary>
    public sealed class BEPAccessories_103 : AccessoryEffect
    {
        private readonly AccessoryActivation damageReduction = new AccessoryActivation(1);

        public override int ModifyIncomingAttack(BattleUnitModel attacker, int damage)
        {
            if (!damageReduction.TryEnter(Owner, out var activation))
                return damage;

            using (activation)
            {
                return System.Math.Max(0, damage - 1);
            }
        }
    }
}
