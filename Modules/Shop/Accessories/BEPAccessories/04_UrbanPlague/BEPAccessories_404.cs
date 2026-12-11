using LOR_DiceSystem;

namespace BEPLibraryShop
{
    /// <summary>視線の試験端子 / Gaze Test Contact</summary>
    public sealed class BEPAccessories_404 : AccessoryEffect
    {
        private readonly AccessoryActivation paralysisBuff = new AccessoryActivation(2);

        public override void OnHit(BattleDiceBehavior die, BattleUnitModel target)
        {
            if (target != null &&
                die?.Detail == BehaviourDetail.Hit &&
                paralysisBuff.TryEnter(Owner, out var activation))
            {
                using (activation)
                {
                    target.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Paralysis, 1, Owner);
                }
            }
        }
    }
}
