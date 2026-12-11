namespace BEPKeywordSet
{
    // An ability can call base at the exact point its page should enter the waiting list,
    // or omit it on a use that permanently consumes the page. Ordinary XML pages need no script.
    public abstract class Recollection_Ability : DiceCardSelfAbilityBase
    {
        public override string[] Keywords => new[] { "BEPReturnCard" };
        protected virtual int UnconfiguredWait(BattleDiceCardModel page) => 0;

        protected void StartRecollection(BattleUnitModel unit, BattleDiceCardModel page)
        {
            if (PageInscription_Effects.IsLoreOnlyRecollection(this)) return;
            if (!Page_Keywords.TryGetRecollectionWait(page.GetID(), out int wait))
                wait = UnconfiguredWait(page);
            if (wait > 0) Recollection_Runtime.Start(unit, page, wait);
        }

        public override void OnUseCard()
        {
            if (!card.isKeepedCard) StartRecollection(owner, card.card);
        }

        public override void OnUseInstance(BattleUnitModel unit, BattleDiceCardModel self, BattleUnitModel targetUnit) =>
            StartRecollection(unit, self);
    }
}
