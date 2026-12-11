using System;
using System.Collections.Generic;
using System.Linq;

namespace BEPKeywordSet
{
    public sealed class Recollection_Buff : BattleUnitBuf
    {
        private readonly Dictionary<BattleDiceCardModel, int> waiting = new Dictionary<BattleDiceCardModel, int>();
        public IReadOnlyDictionary<BattleDiceCardModel, int> Waiting => waiting;
        protected override string keywordId => "BEPReturnCardBuff";
        protected override string keywordIconId => "BEPReturnCard";

        public override void OnRoundStart()
        {
            if (!BattleFeatureHooks.HandsEnabled) AdvanceWaitingPages();
        }

        internal void SetWait(BattleDiceCardModel page, int wait)
        {
            waiting[page] = Math.Max(1, wait);
            stack = waiting.Count;
        }

        public void AdjustWait(BattleDiceCardModel page, int change)
        {
            if (waiting.TryGetValue(page, out int wait))
                SetWait(page, (int)Math.Max(1L, Math.Min(int.MaxValue, (long)wait + change)));
        }

        public bool RemoveCard(BattleDiceCardModel page)
        {
            if (!waiting.Remove(page)) return false;
            BattleFeatureHooks.Remove(_owner, page);
            RefreshCount();
            return true;
        }

        private void RefreshCount()
        {
            stack = waiting.Count;
            if (stack == 0) Destroy();
        }

        private static void PrepareReturn(BattleDiceCardModel page)
        {
            page.exhaust = page.temporary;
            page.costSpended = false;
        }

        public void ReturnAllToDeck()
        {
            var cards = _owner.allyCardDetail;
            var pages = waiting.Keys.ToList();
            foreach (var page in pages)
            {
                PrepareReturn(page);
                RemoveCard(page);
            }
            cards.AddCardToDeck(pages);
            cards.Shuffle();
        }

        public void AdvanceWaitingPages()
        {
            foreach (var page in waiting.Keys.ToArray())
            {
                if (!waiting.TryGetValue(page, out int wait)) continue;
                if (wait > 1)
                    waiting[page] = wait - 1;
                else
                {
                    PrepareReturn(page);
                    // Leave the stored copy in place until the hand runtime has looked
                    // up its return destination, but let OnAddToHand see it as returned.
                    waiting.Remove(page);
                    stack = waiting.Count;
                    try { BattleFeatureHooks.ReturnWaiting(_owner, page); }
                    finally
                    {
                        // An external OnAddToHand script may abort the transfer.
                        if (!waiting.ContainsKey(page) &&
                            BattleFeatureHooks.GetHandId(_owner, page) == BattleFeatureHooks.RecollectionId)
                            waiting[page] = wait;
                        RefreshCount();
                    }
                }
            }
        }
    }
}
