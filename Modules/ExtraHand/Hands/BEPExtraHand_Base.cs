namespace BEPKeywordSet
{
    public abstract class BEPExtraHand_Base
    {
        public BattleUnitModel Owner { get; internal set; }
        public string HandId { get; internal set; }

        public virtual void OnRoundStart() { }
        public virtual void OnPageAdded(BattleDiceCardModel page) { }
        public virtual void OnPageUsed(BattleDiceCardModel page) { }
        public virtual void OnPageMoved(BattleDiceCardModel page) { }
        public virtual void OnStartBattle() { }
        public virtual void OnRoundEnd() { }
        public virtual void OnDrawPage(BattleDiceCardModel page, ExtendedHand_PageVisual visual) { }
    }
}
