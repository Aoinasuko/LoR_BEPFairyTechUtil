namespace BEPLibraryShop
{
    /// <summary>曲芸師の投げ輪 / Juggler’s Hoop</summary>
    public sealed class BEPAccessories_507 : AccessoryEffect
    {
        private readonly AccessoryActivation quicknessBuff = new AccessoryActivation(2);

        public override void OnDiscard(BattleDiceCardModel page)
        {
            if (!quicknessBuff.TryEnter(Owner, out var activation))
                return;

            using (activation)
            {
                Owner.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Quickness, 1, Owner);
            }
        }
    }
}
