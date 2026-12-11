namespace BEPLibraryShop
{
    /// <summary>唯一の指令書入れ / Prescript Folio</summary>
    public sealed class BEPAccessories_511 : AccessoryEffect
    {
        private readonly AccessoryActivation powerBonus = new AccessoryActivation(3);
        private readonly AccessoryActivation pageDraw = new AccessoryActivation(1);

        public override void BeforeRollDice(BattleDiceBehavior die)
        {
            if (Owner.allyCardDetail.IsHighlander() &&
                powerBonus.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    die.ApplyDiceStatBonus(new DiceStatBonus { power = 2 });
                }
            }
        }

        public override void OnUsePage(BattlePlayingCardDataInUnitModel page)
        {
            if (page.card?.GetOriginCost() >= 3 &&
                Owner.allyCardDetail.IsHighlander() &&
                pageDraw.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.allyCardDetail.DrawCards(2);
                }
            }
        }
    }
}
