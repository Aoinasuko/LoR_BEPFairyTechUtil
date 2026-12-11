namespace BEPKeywordSet
{
    public static partial class DiceUtilities
    {
        /// <summary>Read the matching live callback on this playing page, including delegated child scripts.</summary>
        public static bool TryGetResonanceContext(DiceCardSelfAbilityBase ability, Resonance_Timing timing,
            out Resonance_Context context)
        {
            context = Resonance_Effects.Current;
            if (ability != null && context != null && context.Timing == timing &&
                (ability.card == context.Page || context.Page.cardAbility == ability)) return true;
            context = null;
            return false;
        }

        /// <summary>Read the matching live callback on this die, including native dice copies sharing an ability list.</summary>
        public static bool TryGetResonanceContext(DiceCardAbilityBase ability, Resonance_Timing timing,
            out Resonance_Context context)
        {
            context = Resonance_Effects.Current;
            if (ability != null && context?.Die != null && context.Timing == timing &&
                (ability.behavior == context.Die || context.Die.abilityList?.Contains(ability) == true)) return true;
            context = null;
            return false;
        }

        /// <summary>Test the inclusive Resonance threshold inside the requested timing of this page ability.</summary>
        public static bool HasResonance(DiceCardSelfAbilityBase ability, Resonance_Timing timing, int minimum) =>
            minimum >= 0 && TryGetResonanceContext(ability, timing, out var context) && context.Resonance >= minimum;

        /// <summary>Test the inclusive Resonance threshold inside the requested timing of this die ability.</summary>
        public static bool HasResonance(DiceCardAbilityBase ability, Resonance_Timing timing, int minimum) =>
            minimum >= 0 && TryGetResonanceContext(ability, timing, out var context) && context.Resonance >= minimum;

        /// <summary>Heads rolled by this side in the current Scene, including Resonance Coins.</summary>
        public static int GetResonance(Faction side)
        {
            if (side != Faction.Player && side != Faction.Enemy) return 0;
            Coin_Scene.GetScore(side, out int heads, out _);
            return heads;
        }

        /// <summary>Current Scene Resonance shared by the owner's side.</summary>
        public static int GetResonance(BattleUnitModel owner) => owner == null ? 0 : GetResonance(owner.faction);

        public static bool HasResonance(Faction side, int minimum) =>
            (side == Faction.Player || side == Faction.Enemy) && GetResonance(side) >= minimum;

        public static bool HasResonance(BattleUnitModel owner, int minimum) =>
            owner != null && HasResonance(owner.faction, minimum);

        /// <summary>Resonance immediately after this coin's most recent live flip, including its own heads.</summary>
        public static bool TryGetResonanceAtRoll(BattleDiceBehavior die, out int value)
        {
            if (Coin_Scene.IsLiveDie(die) && Coin_Die.IsCoin(die.behaviourInCard) && Coin_Runtime.TryGetEvent(die, out var toss) &&
                toss.SceneId == Coin_Scene.SceneId && toss.Sequence > 0 && toss.Side == die.owner.faction)
            {
                value = toss.HeadsAfter;
                return true;
            }
            value = 0;
            return false;
        }

        public static bool HasResonanceAtRoll(BattleDiceBehavior die, int minimum) =>
            TryGetResonanceAtRoll(die, out int value) && value >= minimum;

        /// <summary>Current Resonance for a live coin's native hit, clash win, or clash loss callback.</summary>
        public static bool TryGetResonanceAtEvent(BattleDiceBehavior die, out int value)
        {
            if (TryGetResonanceAtRoll(die, out _))
            {
                value = GetResonance(die.owner);
                return true;
            }
            value = 0;
            return false;
        }

        public static bool HasResonanceAtEvent(BattleDiceBehavior die, int minimum) =>
            TryGetResonanceAtEvent(die, out int value) && value >= minimum;

        /// <summary>Current Resonance for the native use of a combat page, before its dice roll.</summary>
        public static bool TryGetResonanceOnUse(BattlePlayingCardDataInUnitModel page, out int value)
        {
            if (Coin_Scene.IsLivePage(page) && !page.isKeepedCard)
            {
                value = GetResonance(page.owner);
                return true;
            }
            value = 0;
            return false;
        }

        public static bool HasResonanceOnUse(BattlePlayingCardDataInUnitModel page, int minimum) =>
            TryGetResonanceOnUse(page, out int value) && value >= minimum;
    }
}
