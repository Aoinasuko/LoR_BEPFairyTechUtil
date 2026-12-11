namespace BEPKeywordSet
{
    public enum Resonance_Timing { OnRoll, OnUse, OnHit, OnClashWin, OnClashLose }

    public sealed class Resonance_Context
    {
        public Resonance_Timing Timing { get; }
        public BattlePlayingCardDataInUnitModel Page { get; }
        public BattleDiceBehavior Die { get; }
        public BattleUnitModel Owner => Page.owner;
        public BattleUnitModel Target { get; }
        public int Resonance { get; }

        internal Resonance_Context(Resonance_Timing timing, BattlePlayingCardDataInUnitModel page,
            BattleDiceBehavior die, BattleUnitModel target, int resonance)
        {
            Timing = timing;
            Page = page;
            Die = die;
            Target = target;
            Resonance = resonance;
        }
    }
}
