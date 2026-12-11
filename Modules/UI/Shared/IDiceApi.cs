using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal interface IDiceApi
    {
        bool IsNonStandardDie(BattleDiceBehavior die);
        void MarkNonStandardDie(DiceBehaviour definition);
        bool TryConvertToCoin(BattlePlayingCardDataInUnitModel page, int diceIndex, int coinPower, bool resonance);
        void SetBasePower(BattlePlayingCardDataInUnitModel page, int power);
        bool TryGetBasePower(BattlePlayingCardDataInUnitModel page, out int power);
        bool TryGetResonanceContext(DiceCardSelfAbilityBase ability, Resonance_Timing timing, out Resonance_Context context);
        bool TryGetResonanceContext(DiceCardAbilityBase ability, Resonance_Timing timing, out Resonance_Context context);
        bool HasResonance(DiceCardSelfAbilityBase ability, Resonance_Timing timing, int minimum);
        bool HasResonance(DiceCardAbilityBase ability, Resonance_Timing timing, int minimum);
        int GetResonance(Faction side);
        int GetResonance(BattleUnitModel owner);
        bool HasResonance(Faction side, int minimum);
        bool HasResonance(BattleUnitModel owner, int minimum);
        bool TryGetResonanceAtRoll(BattleDiceBehavior die, out int value);
        bool HasResonanceAtRoll(BattleDiceBehavior die, int minimum);
        bool TryGetResonanceAtEvent(BattleDiceBehavior die, out int value);
        bool HasResonanceAtEvent(BattleDiceBehavior die, int minimum);
        bool TryGetResonanceOnUse(BattlePlayingCardDataInUnitModel page, out int value);
        bool HasResonanceOnUse(BattlePlayingCardDataInUnitModel page, int minimum);
    }
}
