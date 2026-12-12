using System;

namespace BEPKeywordSet
{
    public sealed class Poison_Buff : BattleUnitBuf
    {
        protected override string keywordId => "BEPPoison";
        protected override string keywordIconId => keywordId;
        public override BufPositiveType positiveType => BufPositiveType.Negative;

        internal static Poison_Buff Active(BattleUnitModel unit) =>
            unit?.bufListDetail?.GetActivatedBufList()?.Find(b => b is Poison_Buff && !b.IsDestroyed()) as Poison_Buff;

        internal static void Add(BattleUnitModel unit, int amount)
        {
            var buffs = unit?.bufListDetail;
            if (buffs == null || amount <= 0) return;

            var current = Active(unit);
            var incoming = new Poison_Buff { stack = amount };
            if (current == null)
                buffs.AddBuf(incoming);
            else if (buffs.CanAddBuf(incoming))
                current.stack = (int)Math.Min(int.MaxValue, (long)current.stack + amount);
        }

        public override void BeforeRollDice(BattleDiceBehavior behavior)
        {
            if (stack <= 0) return;
            behavior.ApplyDiceStatBonus(new DiceStatBonus { min = -stack });
        }

        public override void OnRollDice(BattleDiceBehavior behavior)
        {
            if (stack <= 0) return;
            _owner.TakeDamage(stack, DamageType.Buf);
            stack /= 2;
            if (stack == 0) Destroy();
        }
    }
}
