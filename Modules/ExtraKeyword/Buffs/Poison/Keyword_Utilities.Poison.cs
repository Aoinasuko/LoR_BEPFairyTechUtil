using DeviceOfHermes;

namespace BEPKeywordSet
{
    public static partial class Keyword_Utilities
    {
        /// <summary>Applies Poison immediately, adding to any active stacks.</summary>
        public static void AddPoison(BattleUnitModel unit, int amount) => Poison_Buff.Add(unit, amount);

        /// <summary>Returns the active Poison count, or zero if absent.</summary>
        public static int GetPoison(BattleUnitModel unit) => unit.GetBufStack<Poison_Buff>() ?? 0;

        public static bool HasPoison(BattleUnitModel unit) => GetPoison(unit) > 0;

        public static bool HasPoisonAtLeast(BattleUnitModel unit, int minimumStacks) =>
            unit?.bufListDetail != null && GetPoison(unit) >= minimumStacks;
    }
}
