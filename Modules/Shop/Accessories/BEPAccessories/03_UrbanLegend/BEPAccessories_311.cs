namespace BEPLibraryShop
{
    /// <summary>奥歯の予備工具箱 / Molar Spare Toolkit</summary>
    public sealed class BEPAccessories_311 : AccessoryEffect
    {
        private readonly AccessoryActivation pageDraw = new AccessoryActivation(2);
        private readonly AccessoryActivation strengthBuff = new AccessoryActivation(1);

        public override void OnDiscard(BattleDiceCardModel page)
        {
            if (pageDraw.TryEnter(Owner, out var pageDrawActivation))
            {
                using (pageDrawActivation)
                {
                    Owner.allyCardDetail.DrawCards(1);
                }
            }

            if (strengthBuff.TryEnter(Owner, out var strengthBuffActivation))
            {
                using (strengthBuffActivation)
                {
                    Owner.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Strength, 1, Owner);
                }
            }
        }
    }
}
