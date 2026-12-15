using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Subtractive_Die
    {
        internal static void Mark(DiceBehaviour die) => DieDefinitions.Mark(die, "BEPSubtractive");
        internal static bool IsSubtractive(DiceBehaviour die) =>
            die?.Type == BehaviourType.Atk && DieDefinitions.Find<BEPExtraDice_Subtractive>(die) != null;
    }
}
