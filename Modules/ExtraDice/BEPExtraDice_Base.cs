namespace BEPKeywordSet
{
    /// <summary>Effect="Example" resolves a public BEPExtraDice_Example. One instance is shared by a definition's dice.</summary>
    public abstract class BEPExtraDice_Base
    {
        public virtual void BeforeRollDice(BattleDiceBehavior die, int power) { }
        public virtual void AfterRollDice(BattleDiceBehavior die, int power) { }
    }
}
