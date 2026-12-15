namespace BEPKeywordSet
{
    // One effect instance is shared by all cards referring to a definition.
    // Return true when the key press is consumed.
    public abstract class BEPExtraKeyword_Base
    {
        public virtual bool OnTab(ExtraKeywordContext context) => false;
        public virtual bool OnShift(ExtraKeywordContext context) => false;
        public virtual bool OnA(ExtraKeywordContext context) => false;
    }

    public sealed class ExtraKeywordContext
    {
        private readonly KeywordBinding binding;

        internal ExtraKeywordContext(KeywordBinding binding, BattleDiceCardModel card, BattleUnitModel owner,
            bool selected, bool shiftHeld)
        {
            this.binding = binding;
            Card = card;
            Owner = owner;
            IsSelected = selected;
            ShiftHeld = shiftHeld;
        }

        public string Id => binding.Definition.Id;
        public BattleDiceCardModel Card { get; }
        public BattleUnitModel Owner { get; }
        public bool IsSelected { get; }
        public bool ShiftHeld { get; }
        public string GetArgument(string name) => binding.Argument(name);
    }
}
