using System.Collections.Generic;
using System.Reflection;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPKeywordSet
{
    internal static class Incineration_Runtime
    {
        private sealed class Incineration_Request
        {
            internal BattleUnitModel Owner;
            internal BattleDiceCardModel Card;
            internal LorId Source;
            internal BattleUnitCardsInHandUI Hand;
            internal BattleDiceCardUI View;
            internal StageModel Stage;
            internal int Round, Wave, Cost;
            internal bool RefreshRequested;
        }

        private sealed class Incineration_DiscardReceipt
        {
            internal BattleUnitModel Owner;
            internal bool Committed;
        }

        private static Incineration_Request pending;
        private static BattleDiceCardModel resolving;
        private static Incineration_DiscardReceipt nativeDiscard;
        private static BattleDiceCardModel reservingLight;
        private static int battleGeneration;

        private static bool InHand(BattleUnitModel owner, BattleDiceCardModel card) =>
            owner?.faction == Faction.Player && owner.allyCardDetail != null && card != null &&
            (BattleFeatureHooks.GetHandId(owner, card) != null ? BattleFeatureHooks.CanIncinerate(owner, card) :
                DeckExtension.Hand(owner.allyCardDetail)?.Contains(card) == true);

        internal static bool IsBusy => pending != null || resolving != null;
        internal static bool IsReserved(BattleDiceCardModel card) =>
            card != null && (card == pending?.Card || card == resolving);

        private static bool AwaitingAnimation(BattleDiceCardModel card) =>
            resolving == null && card != null && card == pending?.Card;

        private static bool CanPay(BattleUnitModel owner, int cost) =>
            cost == 0 || cost <= owner.cardSlotDetail.PlayPoint - owner.cardSlotDetail.ReservedPlayPoint;

        internal static bool CanStart(BattleUnitModel owner, BattleDiceCardModel card, out int cost)
        {
            cost = 0;
            var stage = Singleton<StageController>.Instance;
            return stage.battleState == StageController.BattleState.Battle &&
                stage.Phase == StageController.StagePhase.ApplyLibrarianCardPhase && !IsBusy &&
                InHand(owner, card) && !owner.IsDead() && owner.cardSlotDetail != null &&
                Page_Keywords.TryGetIncinerationCost(card.XmlData?.id, out cost) && CanPay(owner, cost);
        }

        internal static bool CanStart(BattleDiceCardModel card)
        {
            if (card == null) return false;
            if (InHand(card.owner, card)) return CanStart(card.owner, card, out _);
            // Ruina can draw a card without assigning its owner until it is played.
            foreach (var unit in BattleObjectManager.instance.GetList())
                if (InHand(unit, card)) return CanStart(unit, card, out _);
            return false;
        }

        // Model-only entry for a manual activation without a visible card.
        internal static bool TryDiscard(BattleUnitModel owner, BattleDiceCardModel card)
        {
            return CanStart(owner, card, out int cost) && TryResolve(owner, card, card.GetID(), cost);
        }

        internal static bool TryStart(BattleUnitCardsInHandUI hand, BattleDiceCardUI view,
            BattleUnitModel owner, BattleDiceCardModel card)
        {
            if (!CanStart(owner, card, out int cost)) return false;
            var stage = Singleton<StageController>.Instance;
            var request = new Incineration_Request { Owner = owner, Card = card, Source = card.GetID(), Cost = cost, Hand = hand, View = view,
                Stage = stage.GetStageModel(), Round = stage.RoundTurn, Wave = stage.CurrentWave };
            pending = request;
            if (!Incineration_Effect.TryPlay(view, () => Finish(request))) Finish(request);
            return true;
        }

        private static void Finish(Incineration_Request request)
        {
            // Canceled animations may still report their final frame after a new burn starts.
            if (pending != request) return;
            var stage = Singleton<StageController>.Instance;
            bool sameBattle = !Incineration_Effect.IsQuitting && request.Hand != null &&
                stage.battleState == StageController.BattleState.Battle &&
                stage.Phase == StageController.StagePhase.ApplyLibrarianCardPhase &&
                stage.GetStageModel() == request.Stage && stage.RoundTurn == request.Round && stage.CurrentWave == request.Wave;
            bool redraw = true;
            try
            {
                if (sameBattle && !request.Owner.IsDead() && request.Owner.cardSlotDetail != null && InHand(request.Owner, request.Card) &&
                    request.Card.GetID() == request.Source)
                    redraw = TryResolve(request.Owner, request.Card, request.Source, request.Cost);
            }
            finally
            {
                if (pending == request)
                {
                    pending = null;
                    if (sameBattle && (redraw || request.RefreshRequested)) Refresh(request);
                }
            }
        }

        private static bool TryResolve(BattleUnitModel owner, BattleDiceCardModel card, LorId source, int cost)
        {
            resolving = card;
            int generation = battleGeneration;
            try
            {
                var slots = owner.cardSlotDetail;
                if (cost > 0 && !TryPay(owner, card, source, cost, generation)) return false;
                // Run the ordinary page, buff and passive OnDiscard notifications exactly as
                // Ruina normally would. Only this explicit activation invokes the XML script.
                var receipt = nativeDiscard = new Incineration_DiscardReceipt { Owner = owner };
                var history = owner.history;
                var stage = Singleton<StageController>.Instance;
                int paidRound = stage.RoundTurn;
                // Native discard only accepts cards in its own hand. Lend it this copy
                // for the transfer, so discard listeners and redraws see a normal discard.
                var ordinaryHand = DeckExtension.Hand(owner.allyCardDetail);
                bool fromExtended = BattleFeatureHooks.GetHandId(owner, card) != null;
                if (fromExtended) ordinaryHand.Add(card);
                try { owner.allyCardDetail.DiscardACardByAbility(card); }
                finally
                {
                    if (fromExtended && !receipt.Committed) ordinaryHand.Remove(card);
                    if (cost > 0 && !receipt.Committed)
                    {
                        // A veto or exception before the native transfer cancels only this
                        // payment. Other reservations and spending during the callback survive.
                        if (stage.RoundTurn == paidRound)
                            history.costAtOneRound = System.Math.Max(0, history.costAtOneRound - cost);
                        slots.RecoverPlayPoint(cost);
                    }
                }
                if (!receipt.Committed) return false;
                if (battleGeneration == generation)
                    Incineration_Scripts.Activate(owner, card, source);
                return true;
            }
            finally { nativeDiscard = null; resolving = null; }
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnDiscardByAbility))]
        private static class Patch_RecordDiscard
        {
            // Ruina moves the card to the discard pile just before it notifies passives and pages.
            // Those listeners may immediately redraw it, advance the Scene, or end the Act.
            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleUnitModel __instance, List<BattleDiceCardModel> cards)
            {
                var receipt = nativeDiscard;
                if (receipt == null || receipt.Committed || receipt.Owner != __instance || !cards.Contains(resolving) ||
                    !DeckExtension.Discard(__instance.allyCardDetail).Contains(resolving)) return;
                receipt.Committed = true;
                BattleFeatureHooks.Remove(__instance, resolving);
                Keyword_BattleCounts.Incinerations.Record(__instance);
            }
        }

        private static bool TryPay(BattleUnitModel owner, BattleDiceCardModel card, LorId source, int cost, int generation)
        {
            var slots = owner.cardSlotDetail;
            if (!CanPay(owner, cost)) return false;
            // SpendCost consumes both real and reserved Light. Reserve only this burn's
            // share first so payments for pages already assigned to speed dice remain intact.
            int previousReservation = slots.ReservedPlayPoint;
            bool spent = false;
            reservingLight = card;
            try
            {
                if (!slots.ReserveCost(cost)) return false;
                // ReserveCost notifies other units' passives synchronously. Honor a changed
                // balance or a competing discard before committing the payment.
                if (generation != battleGeneration) return false;
                if (reservingLight == card && card.GetID() == source && InHand(owner, card) &&
                    slots.ReservedPlayPoint - previousReservation >= cost && slots.PlayPoint >= slots.ReservedPlayPoint)
                    spent = slots.SpendCost(cost);
                return spent;
            }
            finally
            {
                reservingLight = null;
                if (!spent && generation == battleGeneration)
                {
                    // The reservation is a shared counter. A listener may already have released
                    // part of our increase, or thrown after reserving. Leave earlier reservations alone.
                    int remaining = System.Math.Min(cost, slots.ReservedPlayPoint - previousReservation);
                    if (remaining > 0) slots.ReserveCost(-remaining);
                }
            }
        }

        private static bool Showing(Incineration_Request request, BattleUnitCardsInHandUI hand) =>
            request != null && hand != null && hand == request.Hand && hand.rootobj != null &&
            hand.rootobj.activeInHierarchy && hand.CurrentHandState == BattleUnitCardsInHandUI.HandState.BattleCard &&
            (hand.SelectedModel ?? hand.HOveredModel) == request.Owner;

        private static void Refresh(Incineration_Request request)
        {
            var hand = request.Hand;
            if (!Showing(request, hand)) return;
            var selected = hand.GetSelectedCard();
            if (selected != null && selected.CardModel == request.Card) BattleHandSelection.ReleaseTargeting(hand);
            hand.UpdateCardList();
        }

        // If another effect discards the reserved page first, it owns that discard. Even if its
        // native OnDiscard draws the very same instance back, the stale Tab must not consume it.
        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.DiscardACardByAbility),
            typeof(List<BattleDiceCardModel>))]
        private static class Patch_OtherDiscard
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(List<BattleDiceCardModel> cardList, BattleUnitModel ____self,
                bool __runOriginal, out Incineration_Request __state)
            {
                __state = null;
                if (!__runOriginal) return;
                if (reservingLight != null && cardList.Contains(reservingLight) && InHand(____self, reservingLight))
                    reservingLight = null;
                if (pending == null || resolving != null ||
                    pending.Owner != ____self || !cardList.Contains(pending.Card)) return;
                __state = pending;
                pending = null;
            }

            private static void Postfix(Incineration_Request __state) { if (__state != null && pending == null) Refresh(__state); }
        }

        [HarmonyPatch(typeof(BattleUnitCardsInHandUI), nameof(BattleUnitCardsInHandUI.UpdateCardList))]
        private static class Patch_HandRefresh
        {
            private static bool Prefix(BattleUnitCardsInHandUI __instance)
            {
                if (!Showing(pending, __instance) || pending.View == null || pending.View.CardModel != pending.Card)
                    return true;
                pending.RefreshRequested = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.OnClick))]
        private static class Patch_CardClick
        {
            private static bool Prefix(BattleDiceCardUI __instance) =>
                !IsReserved(__instance.CardModel) && (pending == null || !Showing(pending, pending.Hand) ||
                !pending.Hand.GetCardUIList().Contains(__instance));
        }

        [HarmonyPatch(typeof(BattleUnitCardsInHandUI), nameof(BattleUnitCardsInHandUI.ApplySelectedCard))]
        private static class Patch_ApplySelection
        {
            private static bool Prefix(BattleUnitCardsInHandUI __instance) => !IsReserved(__instance.GetSelectedCard()?.CardModel);
        }

        [HarmonyPatch(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.OnApplyCard))]
        private static class Patch_ReserveCost
        {
            private static bool Prefix(BattleDiceCardModel card) => !AwaitingAnimation(card);
        }

        [HarmonyPatch(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.AddCard))]
        private static class Patch_AssignCard
        {
            // Once the animation is over, native OnDiscard callbacks may deliberately
            // move or assign the page themselves. Only another manual burn stays blocked.
            private static bool Prefix(BattleDiceCardModel card) => !AwaitingAnimation(card);
        }

        [HarmonyPatch(typeof(StageController), nameof(StageController.CompleteApplyingLibrarianCardPhase))]
        private static class Patch_EndAssignment
        {
            private static bool Prefix() => !IsBusy;
        }

        [HarmonyPatch]
        private static class Patch_BattleReset
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(StageController), "InitCommon");
                yield return AccessTools.DeclaredMethod(typeof(StageController), nameof(StageController.ClearBattle));
                yield return AccessTools.DeclaredMethod(typeof(StageController), nameof(StageController.ClearResources));
                yield return AccessTools.DeclaredMethod(typeof(StageController), nameof(StageController.EndBattle));
            }

            private static void Prefix()
            {
                pending = null;
                nativeDiscard = null;
                battleGeneration++;
            }
        }
    }
}
