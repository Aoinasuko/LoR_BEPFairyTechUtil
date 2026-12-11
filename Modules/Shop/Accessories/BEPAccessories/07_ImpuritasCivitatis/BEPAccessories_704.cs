namespace BEPLibraryShop
{
    /// <summary>黒手袋の留め釦 / Black Glove Fastener</summary>
    public sealed class BEPAccessories_704 : AccessoryEffect
    {
        private readonly AccessoryActivation pageDraw = new AccessoryActivation(1);

        public override void OnUsePage(BattlePlayingCardDataInUnitModel page)
        {
            if (page.card?.GetOriginCost() >= 3 &&
                pageDraw.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    Owner.allyCardDetail.DrawCards(1);
                }
            }
        }
    }
}
