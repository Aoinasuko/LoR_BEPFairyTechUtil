namespace BEPLibraryShop
{
    /// <summary>事務所の鉛筆 / Office Pencil</summary>
    public sealed class BEPAccessories_105 : AccessoryEffect
    {
        private readonly AccessoryActivation pageDraw = new AccessoryActivation();

        public override void OnReceptionStart()
        {
            if (!pageDraw.TryEnter(Owner, out var activation))
                return;

            using (activation)
            {
                Owner.allyCardDetail.DrawCards(1);
            }
        }
    }
}
