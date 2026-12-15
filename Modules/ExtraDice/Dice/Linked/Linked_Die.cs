using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Linked_Die
    {
        internal static void Mark(DiceBehaviour die) => DieDefinitions.Mark(die, "BEPLinked");
        internal static bool IsLinked(DiceBehaviour die) =>
            DieDefinitions.Find<BEPExtraDice_Linked>(die) != null;
    }
}
