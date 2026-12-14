using System.Collections.Generic;
using System.Runtime.CompilerServices;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class DieChange_Presentation
    {
        private sealed class Change
        {
            internal BattleCardTotalResult Log;
            internal DiceBehaviour Before;
            internal int Pending;
            internal float Flash = float.NegativeInfinity;
        }

        // A page may be replayed or use the same printed ID as another page.
        // Retain the projection only for this copy and this exchange.
        private static readonly ConditionalWeakTable<BattleDiceCardModel, Dictionary<int, Change>> Changes =
            new ConditionalWeakTable<BattleDiceCardModel, Dictionary<int, Change>>();

        private sealed class Binding
        {
            internal BattleDiceCardModel Model;
            internal int Index;
            internal bool Rolled;
        }

        private static readonly ConditionalWeakTable<BattleSimpleActionUI_Dice, Binding> Bindings =
            new ConditionalWeakTable<BattleSimpleActionUI_Dice, Binding>();

        private static Change Get(BattleDiceCardModel model, int index)
        {
            if (model == null || !Changes.TryGetValue(model, out var changes) ||
                !changes.TryGetValue(index, out var entry)) return null;
            return entry.Log == null || entry.Log == model.owner?.battleCardResultLog ? entry : null;
        }

        internal static void Defer(BattlePlayingCardDataInUnitModel page, int diceIndex, List<DiceBehaviour> source) =>
            Record(page, diceIndex, source, true);

        private static void Record(BattlePlayingCardDataInUnitModel page, int index, List<DiceBehaviour> dice, bool defer)
        {
            var changes = Changes.GetOrCreateValue(page.card);
            var log = page.card.owner?.battleCardResultLog;
            for (int i = 0; i < dice.Count; i++)
            {
                if ((index >= 0 && index != i) || dice[i] == null) continue;
                if (!changes.TryGetValue(i, out var entry) || entry.Log != log)
                    changes[i] = entry = new Change { Log = log };
                if (defer)
                {
                    // EndAction rewrites the queued UI snapshot after on-hit effects.
                    // Preserve the previous face until the hit actually appears.
                    if (entry.Pending++ == 0) entry.Before = dice[i];
                }
                else
                {
                    if (entry.Pending > 0) entry.Pending--;
                    entry.Before = entry.Pending > 0 ? dice[i] : null;
                    if (entry.Pending == 0) entry.Log = null;
                    entry.Flash = Time.unscaledTime;
                }
            }
        }

        internal static DiceBehaviour Displayed(BattleDiceCardModel model, int index, DiceBehaviour live) =>
            Get(model, index)?.Before ?? live;

        internal static DiceBehaviour BindSlot(BattleSimpleActionUI_Dice slot, object data)
        {
            var binding = Bindings.GetOrCreateValue(slot);
            binding.Rolled = false;
            DiceBehaviour die;
            switch (data)
            {
                case BattleDiceBehavior live:
                    binding.Model = live.card?.card;
                    binding.Index = live.Index;
                    die = live.behaviourInCard;
                    break;
                case BattleDiceBehaviourUI queued:
                    binding.Model = queued.cardmodel;
                    binding.Index = queued.Index;
                    die = queued.behaviourInCard;
                    break;
                case List<BattleCardBehaviourResult> log when log.Count > 0:
                    // Completed rolls already contain their own historical definition.
                    binding.Model = log[0].cardModel;
                    binding.Index = log[0].behaviourIdx;
                    binding.Rolled = true;
                    die = log[0].behaviourRawData;
                    break;
                default:
                    binding.Model = null;
                    return null;
            }
            var change = Get(binding.Model, binding.Index);
            BindFlash(slot, change);
            if (binding.Rolled || change?.Before == null || change.Before == die) return die;
            slot.SetRangeText(change.Before);
            return change.Before;
        }

        private static void BindFlash(BattleSimpleActionUI_Dice slot, Change change) =>
            DieChange_Flash.Bind(slot.img_diceFace, change?.Flash ?? float.NegativeInfinity);

        internal static void BindCard(BattleDiceCardUI view)
        {
            for (int i = 0; i < view.img_behaviourDetatilList.Count; i++)
            {
                float start = Get(view.CardModel, i)?.Flash ?? float.NegativeInfinity;
                DieChange_Flash.Bind(view.img_behaviourDetatilList[i], start);
                if (i < view.ui_behaviourDescList.Count)
                    DieChange_Flash.Bind(view.ui_behaviourDescList[i].img_detail, start);
            }
        }

        internal static void Play(BattlePlayingCardDataInUnitModel page, int diceIndex, List<DiceBehaviour> destination)
        {
            if (ReferenceEquals(page.owner?.view, null) && !Coin_ActionPreview.HasViews) return;
            Record(page, diceIndex, destination, false);
            Coin_ActionPreview.Refresh(page, includeHand: true);
            var view = page.owner?.view?.diceActionUI;
            if (view == null || !view.rootCanvas.enabled) return;
            foreach (var slot in Coin_Presentation.Slots(view))
            {
                if (!slot.isActiveAndEnabled || !Bindings.TryGetValue(slot, out var binding) ||
                    binding.Model != page.card) continue;
                int index = binding.Index;
                if (index < 0 || index >= destination.Count || (diceIndex >= 0 && index != diceIndex)) continue;
                var target = destination[index];
                if (target == null) continue;
                // Preserve the losing die's number and destruction animation.
                if (!binding.Rolled && slot.imgDetailIcon_Center.enabled)
                    Retained_DiePresentation.RefreshQueued(slot, target);
                BindFlash(slot, Get(binding.Model, index));
            }
        }
    }
}
