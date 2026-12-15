using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Retained_Die
    {
        internal static void Mark(DiceBehaviour die) => DieDefinitions.Mark(die, "BEPRetained");
        internal static bool IsRetained(DiceBehaviour die) =>
            DieDefinitions.Find<BEPExtraDice_Retained>(die) != null;
    }
}
