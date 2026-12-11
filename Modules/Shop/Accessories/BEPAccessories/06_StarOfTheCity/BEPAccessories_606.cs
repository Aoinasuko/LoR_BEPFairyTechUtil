namespace BEPLibraryShop
{
    /// <summary>代行者の封印鍵 / Proxy’s Seal Key</summary>
    public sealed class BEPAccessories_606 : AccessoryEffect
    {
        private readonly AccessoryActivation pageDraw = new AccessoryActivation(2);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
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
