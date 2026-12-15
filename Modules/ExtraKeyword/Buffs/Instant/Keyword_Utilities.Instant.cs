using DeviceOfHermes;

namespace BEPKeywordSet
{
    public static partial class Keyword_Utilities
    {
        /// <summary>Adds stacks of Instant for the next Scene. Stacks raise the cost limit of one extra Speed die.</summary>
        public static void AddInstantNextScene(BattleUnitModel owner, int amount) =>
            Instant_Buff.AddNextScene(owner, amount);

        /// <summary>Returns whether the unit has one or more active stacks of Instant.</summary>
        public static bool HasInstant(BattleUnitModel unit) => HasInstantAtLeast(unit, 1);

        /// <summary>Compares active Instant stacks with the inclusive minimum. Queued stacks are excluded.</summary>
        public static bool HasInstantAtLeast(BattleUnitModel unit, int minimumStacks)
        {
            if (unit?.bufListDetail == null) return false;
            int stacks = unit.GetBufStack<Instant_Buff>() ?? 0;
            return stacks >= minimumStacks;
        }
    }
}
