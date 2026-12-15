using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Guaranteed_Die
    {
        internal static void Mark(DiceBehaviour die) => DieDefinitions.Mark(die, "BEPGuaranteed");
        internal static bool IsGuaranteed(DiceBehaviour die) =>
            DieDefinitions.Find<BEPExtraDice_Guaranteed>(die) != null;
    }
}
