using LimbufOfHermes;

namespace BEPFTU.PageExplorationBattle
{
    internal static class ExplorationHermes
    {
        private static bool CanReceive(BattleUnitModel owner, int amount) =>
            amount > 0 && owner?.bufListDetail != null && !owner.IsDead() && !owner.IsExtinction();

        internal static void AddShield(BattleUnitModel owner, int amount, BattleUnitModel source)
        {
            if (!CanReceive(owner, amount)) return;

            // Hermes assigns the keyword when the game scene starts. Barrier.OnAddBuf
            // immediately attaches both HP displays, so a preview unit cannot receive it.
            var barrier = LimKeywordBuf.Barrier;
            if (barrier == KeywordBuf.None || owner.view == null || owner.view.unitBottomStatUI == null) return;
            var ui = SingletonBehavior<BattleManagerUI>.Instance;
            if (ui == null || ui.ui_unitListInfoSummary == null || ui.ui_unitListInfoSummary.GetProfileUI(owner) == null) return;

            // Let Hermes handle stacking, damage absorption and end-of-Scene expiry.
            owner.bufListDetail.AddKeywordBufThisRoundByCard(barrier, amount, source);
        }

        internal static void AddClashPowerUp(BattleUnitModel owner, int amount, BattleUnitModel source)
        {
            if (!CanReceive(owner, amount)) return;
            // Queue the next Scene even if the current page has no rolls left.
            var buff = LimKeywordBuf.ClashPowerUp;
            if (buff != KeywordBuf.None) owner.bufListDetail.AddKeywordBufByCard(buff, amount, source);
        }
    }
}
