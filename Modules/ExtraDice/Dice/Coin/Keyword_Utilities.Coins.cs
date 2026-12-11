namespace BEPKeywordSet
{
    public static partial class DiceUtilities
    {
        /// <summary>Read the last recorded coin flip, including heads with zero power.</summary>
        public static bool TryGetCoinResult(BattleDiceBehavior die, out bool heads, out int delta) =>
            Coin_Runtime.TryGetResult(die, out heads, out delta);

        /// <summary>Convert a printed die (zero-based) on this playing page, preserving its detail and abilities.</summary>
        public static bool TryConvertToCoin(BattlePlayingCardDataInUnitModel page, int diceIndex, int coinPower,
            bool resonance = false) => Coin_PageOverrides.TryConvert(page, diceIndex, coinPower, resonance);

        /// <summary>Set the signed basis for the first coin rolled by this playing page.</summary>
        public static void SetBasePower(BattlePlayingCardDataInUnitModel page, int power) =>
            Coin_PageOverrides.SetBasePower(page, power);

        /// <summary>Read this play's base power, including an explicitly configured zero.</summary>
        public static bool TryGetBasePower(BattlePlayingCardDataInUnitModel page, out int power) =>
            Coin_PageOverrides.TryGetBasePower(page, out power);
    }
}
