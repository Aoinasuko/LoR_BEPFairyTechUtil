namespace BEPLibraryShop
{
    /// <summary>伝令の封蝋 / Proselyte’s Seal</summary>
    public sealed class BEPAccessories_506 : AccessoryEffect
    {
        private readonly AccessoryActivation pageDraw = new AccessoryActivation(1);

        public override void OnUsePage(BattlePlayingCardDataInUnitModel page)
        {
            if (Owner.allyCardDetail.IsHighlander() &&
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
