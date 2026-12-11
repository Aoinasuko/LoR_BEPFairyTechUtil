using LOR_DiceSystem;

namespace BEPKeywordSet
{
    public static partial class Keyword_Utilities
    {
        public static bool IsNonStandardDie(this BattleDiceBehavior die) => BattleFeatureHooks.Dice?.IsNonStandardDie(die) ?? false;
        public static void MarkNonStandardDie(DiceBehaviour definition) => BattleFeatureHooks.Dice?.MarkNonStandardDie(definition);
        public static bool TryConvertToCoin(BattlePlayingCardDataInUnitModel page, int diceIndex, int coinPower, bool resonance = false) => BattleFeatureHooks.Dice?.TryConvertToCoin(page, diceIndex, coinPower, resonance) ?? false;
        public static void SetBasePower(BattlePlayingCardDataInUnitModel page, int power) => BattleFeatureHooks.Dice?.SetBasePower(page, power);
        public static bool TryGetBasePower(BattlePlayingCardDataInUnitModel page, out int power)
        {
            power = 0;
            return BattleFeatureHooks.Dice?.TryGetBasePower(page, out power) ?? false;
        }
        public static bool TryGetResonanceContext(this DiceCardSelfAbilityBase ability, Resonance_Timing timing, out Resonance_Context context)
        {
            context = null;
            return BattleFeatureHooks.Dice?.TryGetResonanceContext(ability, timing, out context) ?? false;
        }
        public static bool TryGetResonanceContext(this DiceCardAbilityBase ability, Resonance_Timing timing, out Resonance_Context context)
        {
            context = null;
            return BattleFeatureHooks.Dice?.TryGetResonanceContext(ability, timing, out context) ?? false;
        }
        public static bool HasResonance(this DiceCardSelfAbilityBase ability, Resonance_Timing timing, int minimum) => BattleFeatureHooks.Dice?.HasResonance(ability, timing, minimum) ?? false;
        public static bool HasResonance(this DiceCardAbilityBase ability, Resonance_Timing timing, int minimum) => BattleFeatureHooks.Dice?.HasResonance(ability, timing, minimum) ?? false;
        public static int GetResonance(Faction side) => BattleFeatureHooks.Dice?.GetResonance(side) ?? 0;
        public static int GetResonance(BattleUnitModel owner) => BattleFeatureHooks.Dice?.GetResonance(owner) ?? 0;
        public static bool HasResonance(Faction side, int minimum) => BattleFeatureHooks.Dice?.HasResonance(side, minimum) ?? false;
        public static bool HasResonance(BattleUnitModel owner, int minimum) => BattleFeatureHooks.Dice?.HasResonance(owner, minimum) ?? false;
        public static bool TryGetResonanceAtRoll(BattleDiceBehavior die, out int value)
        {
            value = 0;
            return BattleFeatureHooks.Dice?.TryGetResonanceAtRoll(die, out value) ?? false;
        }
        public static bool HasResonanceAtRoll(BattleDiceBehavior die, int minimum) => BattleFeatureHooks.Dice?.HasResonanceAtRoll(die, minimum) ?? false;
        public static bool TryGetResonanceAtEvent(BattleDiceBehavior die, out int value)
        {
            value = 0;
            return BattleFeatureHooks.Dice?.TryGetResonanceAtEvent(die, out value) ?? false;
        }
        public static bool HasResonanceAtEvent(BattleDiceBehavior die, int minimum) => BattleFeatureHooks.Dice?.HasResonanceAtEvent(die, minimum) ?? false;
        public static bool TryGetResonanceOnUse(BattlePlayingCardDataInUnitModel page, out int value)
        {
            value = 0;
            return BattleFeatureHooks.Dice?.TryGetResonanceOnUse(page, out value) ?? false;
        }
        public static bool HasResonanceOnUse(BattlePlayingCardDataInUnitModel page, int minimum) => BattleFeatureHooks.Dice?.HasResonanceOnUse(page, minimum) ?? false;
    }
}
