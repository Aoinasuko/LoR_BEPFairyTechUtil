using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>路灯守の徽章 / Lamplighter’s Badge</summary>
    public sealed class BEPAccessories_210 : AccessoryEffect
    {
        private readonly AccessoryActivation enduranceBuff = new AccessoryActivation(1);
        private readonly AccessoryActivation pageDraw = new AccessoryActivation(1);

        public override void OnClashWin(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (die?.Detail == BehaviourDetail.Guard &&
                enduranceBuff.TryEnter(Owner, out var enduranceBuffActivation))
            {
                using (enduranceBuffActivation)
                {
                    Owner.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Endurance, 1, Owner);
                }
            }

            if (die?.Detail == BehaviourDetail.Evasion &&
                pageDraw.TryEnter(Owner, out var pageDrawActivation))
            {
                using (pageDrawActivation)
                {
                    Owner.allyCardDetail.DrawCards(1);
                }
            }
        }
    }
}
