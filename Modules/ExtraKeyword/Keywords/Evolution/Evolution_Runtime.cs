using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class Evolution_Runtime
    {
        // The game creates a fresh StageModel even when retrying the same invitation.
        private static readonly ConditionalWeakTable<StageModel, Evolution_Battle> Battles = new ConditionalWeakTable<StageModel, Evolution_Battle>();

        private sealed class Evolution_Battle
        {
            internal readonly ConditionalWeakTable<BattleDiceCardModel, Evolution_Progress> Cards = new ConditionalWeakTable<BattleDiceCardModel, Evolution_Progress>();
            internal readonly ConditionalWeakTable<BattlePlayingCardDataInUnitModel, object> Played = new ConditionalWeakTable<BattlePlayingCardDataInUnitModel, object>();
            internal readonly ConditionalWeakTable<BattleUnitModel, List<Evolution_Pending>> Hands = new ConditionalWeakTable<BattleUnitModel, List<Evolution_Pending>>();
        }

        private sealed class Evolution_Progress
        {
            internal readonly Dictionary<LorId, int> FaceUses = new Dictionary<LorId, int>();
            internal bool Retired;
            internal bool Evolved;
        }

        private sealed class Evolution_Pending
        {
            internal BattleDiceCardModel Original, Evolved;
            internal BattleAllyCardDetail SourceDeck;
            internal int Round, Wave;
        }

        private sealed class Evolution_Use
        {
            internal BattleUnitModel Owner;
            internal BattleDiceCardModel Card;
            internal LorId Face, Target;
            internal int Uses, Round, Wave;
            internal StageModel Stage;
            internal BattleAllyCardDetail Deck;
        }

        internal static bool IsEvolved(BattleDiceCardModel card)
        {
            var stage = Singleton<StageController>.Instance.GetStageModel();
            return card != null && stage != null && Battles.TryGetValue(stage, out var battle) &&
                battle.Cards.TryGetValue(card, out var progress) && progress.Evolved;
        }

        private static Evolution_Use Capture(BattleUnitModel owner, BattleDiceCardModel card)
        {
            if (owner?.allyCardDetail == null || card == null) return null;
            var face = card.GetID();
            if (!Page_Keywords.TryGetEvolution(face, out var uses, out var target)) return null;
            var stage = Singleton<StageController>.Instance;
            return stage.GetStageModel() == null ? null : new Evolution_Use { Owner = owner, Card = card, Face = face, Target = target,
                Uses = uses, Round = stage.RoundTurn, Wave = stage.CurrentWave, Stage = stage.GetStageModel(), Deck = owner.allyCardDetail };
        }

        internal static bool AdvanceInHand(BattleUnitModel owner, BattleDiceCardModel page)
        {
            if (page == null || owner?.allyCardDetail == null || owner.IsDead() ||
                !DeckExtension.Hand(owner.allyCardDetail).Contains(page)) return false;
            return Advance(Capture(owner, page));
        }

        private static bool Advance(Evolution_Use use, BattlePlayingCardDataInUnitModel action = null)
        {
            if (use == null || Singleton<StageController>.Instance.GetStageModel() != use.Stage) return false;
            var battle = Battles.GetOrCreateValue(use.Stage);
            var progress = battle.Cards.GetOrCreateValue(use.Card);
            if (progress.Retired) return false;
            if (action != null)
            {
                if (battle.Played.TryGetValue(action, out _)) return false;
                battle.Played.Add(action, new object());
            }

            progress.FaceUses.TryGetValue(use.Face, out var count);
            if (count + 1 < use.Uses)
            {
                progress.FaceUses[use.Face] = count + 1;
                return true;
            }
            var print = ItemXmlDataList.instance.GetCardItem(use.Target, true);
            if (print?.Spec == null || print.isError) return false;
            var evolved = BattleDiceCardModel.CreatePlayingCard(print);
            evolved.owner = use.Owner;
            if (print.IsPersonal() || print.IsFloorEgo())
                ExtendedHand_CardPiles.UseOrdinaryPiles(use.Owner, evolved);

            progress.Retired = true;
            use.Card.ReserveExhaust();
            Recollection_Runtime.Get(use.Owner)?.RemoveCard(use.Card);
            RemoveOriginal(use.Owner, use.Deck, use.Card);
            battle.Hands.GetOrCreateValue(use.Owner).Add(new Evolution_Pending { Original = use.Card, Evolved = evolved,
                SourceDeck = use.Deck, Round = use.Round, Wave = use.Wave });
            Keyword_BattleCounts.Evolutions.Record(use.Owner);
            return true;
        }

        private static void RemoveOriginal(BattleUnitModel owner, BattleAllyCardDetail deck, BattleDiceCardModel original)
        {
            Recollection_Runtime.RemoveFromSourcePiles(deck, original);
            DeckExtension.Hand(deck).RemoveAll(card => card == original);
            if (owner.allyCardDetail != deck)
            {
                Recollection_Runtime.RemoveFromSourcePiles(owner.allyCardDetail, original);
                DeckExtension.Hand(owner.allyCardDetail).RemoveAll(card => card == original);
            }
            BattleFeatureHooks.Remove(owner, original);
            ExtendedHand_CardPiles.RemoveSpecial(owner, original);
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnUseCard))]
        private static class Patch_OnPlay
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel __instance, out Evolution_Use __state) =>
                __state = __instance.isKeepedCard ? null : Capture(__instance.owner, __instance.card);

            private static void Postfix(BattlePlayingCardDataInUnitModel __instance, Evolution_Use __state, bool __runOriginal)
            {
                if (__runOriginal) Advance(__state, __instance);
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.AddCard))]
        private static class Patch_OnInstant
        {
            private static void Prefix(BattleUnitModel ____self, BattleDiceCardModel card, out Evolution_Use __state) =>
                __state = card?.GetSpec()?.Ranged == CardRange.Instance ? Capture(____self, card) : null;

            private static void Postfix(Evolution_Use __state, bool __runOriginal)
            {
                if (__runOriginal) Advance(__state);
            }
        }

        [HarmonyPatch(typeof(Recollection_Runtime), nameof(Recollection_Runtime.Wait))]
        private static class Patch_PreventReturn
        {
            private static bool Prefix(BattleDiceCardModel page)
            {
                var stage = Singleton<StageController>.Instance.GetStageModel();
                return stage == null || page == null || !Battles.TryGetValue(stage, out var battle) ||
                    !battle.Cards.TryGetValue(page, out var progress) || !progress.Retired;
            }
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnDrawCard))]
        private static class Patch_NextScene
        {
            // StageController.DrawCardPhase draws normally first, then calls OnDrawCard before enemy planning.
            private static void Prefix(BattleUnitModel __instance)
            {
                var stage = Singleton<StageController>.Instance;
                var model = stage.GetStageModel();
                if (stage.Phase != StageController.StagePhase.DrawCardPhase || model == null ||
                    !Battles.TryGetValue(model, out var battle) || !battle.Hands.TryGetValue(__instance, out var hand)) return;
                foreach (var pending in hand.ToArray())
                {
                    if (pending.Round == stage.RoundTurn && pending.Wave == stage.CurrentWave || !hand.Remove(pending)) continue;
                    RemoveOriginal(__instance, pending.SourceDeck, pending.Original);
                    Evolution_Presentation.Mark(pending.Evolved, pending.Original);
                    var result = battle.Cards.GetOrCreateValue(pending.Evolved);
                    var deck = __instance.allyCardDetail;
                    // Native AddCardToHand calls OnAddToHand just before it inserts the page.
                    result.Evolved = true;
                    try { deck.AddCardToHand(pending.Evolved, true); }
                    finally { result.Evolved = DeckExtension.Hand(deck).Contains(pending.Evolved); }
                }
            }
        }
    }
}
