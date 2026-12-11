using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal sealed class DiceApi : IDiceApi
    {
        public bool IsNonStandardDie(BattleDiceBehavior die) => DiceUtilities.IsNonStandardDie(die);
        public void MarkNonStandardDie(DiceBehaviour definition) => DiceUtilities.MarkNonStandardDie(definition);
        public bool TryConvertToCoin(BattlePlayingCardDataInUnitModel page, int diceIndex, int coinPower, bool resonance) => DiceUtilities.TryConvertToCoin(page, diceIndex, coinPower, resonance);
        public void SetBasePower(BattlePlayingCardDataInUnitModel page, int power) => DiceUtilities.SetBasePower(page, power);
        public bool TryGetBasePower(BattlePlayingCardDataInUnitModel page, out int power) => DiceUtilities.TryGetBasePower(page, out power);
        public bool TryGetResonanceContext(DiceCardSelfAbilityBase ability, Resonance_Timing timing, out Resonance_Context context) => DiceUtilities.TryGetResonanceContext(ability, timing, out context);
        public bool TryGetResonanceContext(DiceCardAbilityBase ability, Resonance_Timing timing, out Resonance_Context context) => DiceUtilities.TryGetResonanceContext(ability, timing, out context);
        public bool HasResonance(DiceCardSelfAbilityBase ability, Resonance_Timing timing, int minimum) => DiceUtilities.HasResonance(ability, timing, minimum);
        public bool HasResonance(DiceCardAbilityBase ability, Resonance_Timing timing, int minimum) => DiceUtilities.HasResonance(ability, timing, minimum);
        public int GetResonance(Faction side) => DiceUtilities.GetResonance(side);
        public int GetResonance(BattleUnitModel owner) => DiceUtilities.GetResonance(owner);
        public bool HasResonance(Faction side, int minimum) => DiceUtilities.HasResonance(side, minimum);
        public bool HasResonance(BattleUnitModel owner, int minimum) => DiceUtilities.HasResonance(owner, minimum);
        public bool TryGetResonanceAtRoll(BattleDiceBehavior die, out int value) => DiceUtilities.TryGetResonanceAtRoll(die, out value);
        public bool HasResonanceAtRoll(BattleDiceBehavior die, int minimum) => DiceUtilities.HasResonanceAtRoll(die, minimum);
        public bool TryGetResonanceAtEvent(BattleDiceBehavior die, out int value) => DiceUtilities.TryGetResonanceAtEvent(die, out value);
        public bool HasResonanceAtEvent(BattleDiceBehavior die, int minimum) => DiceUtilities.HasResonanceAtEvent(die, minimum);
        public bool TryGetResonanceOnUse(BattlePlayingCardDataInUnitModel page, out int value) => DiceUtilities.TryGetResonanceOnUse(page, out value);
        public bool HasResonanceOnUse(BattlePlayingCardDataInUnitModel page, int minimum) => DiceUtilities.HasResonanceOnUse(page, minimum);
    }
}
