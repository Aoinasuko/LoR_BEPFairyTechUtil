using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.PlayTurnAutoForEnemy))]
    internal static class OpponentPlanningPatch
    {
        private static bool Prefix(BattleUnitModel ____self, int currentDiceSlotIdx)
        {
            if (!Reception.IsOpponent(____self)) return true;
            if (____self.IsDead() || ____self.IsBreakLifeZero() || ____self.IsKnockout() ||
                ____self.turnState == BattleUnitTurnState.BREAK || !____self.IsControlable()) return true;
            int oldSlot = ____self.cardOrder;
            try
            {
                ____self.cardOrder = currentDiceSlotIdx;
                new OpponentPlanner(____self, currentDiceSlotIdx).Play();
                return false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BEPFTU.SimulationBattle.AI] " + e);
                // Only a still-empty slot can fall back to vanilla selection.
                return ____self.cardSlotDetail.cardAry[currentDiceSlotIdx] == null;
            }
            finally { ____self.cardOrder = oldSlot; }
        }
    }

    internal sealed class OpponentPlanner
    {
        private sealed class Page
        {
            internal BattleDiceCardModel Card;
            internal DiceCardXmlInfo Face;
            internal int Flips, Cost, TargetSlot;
            internal BattleUnitModel Target;
            internal double Score;
            internal Page[] OnDice;
        }

        private sealed class Plan
        {
            internal double Value;
            internal Page First;
        }

        private sealed class HandMove
        {
            internal Page Page;
            internal string Name;
            internal HandActionEffect Effect;
            internal Func<bool> Commit;
            internal double Value;
        }

        private sealed class RoundActions
        {
            internal int Round = -1;
            internal readonly Dictionary<BattleDiceCardModel, HashSet<string>> Tried = new Dictionary<BattleDiceCardModel, HashSet<string>>();
            internal bool Contains(BattleDiceCardModel card, string id) => Tried.TryGetValue(card, out var ids) && ids.Contains(id);
            internal void Mark(BattleDiceCardModel card, string id)
            {
                if (!Tried.TryGetValue(card, out var ids)) Tried[card] = ids = new HashSet<string>();
                ids.Add(id);
            }
        }

        private static readonly ConditionalWeakTable<BattleUnitModel, RoundActions> History = new ConditionalWeakTable<BattleUnitModel, RoundActions>();
        private static readonly AccessTools.FieldRef<BattleAllyCardDetail, int> DrawLimit =
            typeof(BattleAllyCardDetail).FieldRefAccess<int>("_maxDrawHand");
        private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardXmlInfo> CardPrint =
            typeof(BattleDiceCardModel).FieldRefAccess<DiceCardXmlInfo>("_xmlData");
        private readonly BattleUnitModel owner;
        private readonly int slot;
        private readonly List<int> openDice = new List<int>();
        private bool MatchIndividualDice => openDice.Count <= 6;
        private readonly RoundActions history;
        private readonly List<BattleUnitModel> units;
        private OpponentCombatScore forecast;
        private readonly List<BattleDiceCardModel> otherPages = new List<BattleDiceCardModel>();
        private readonly Dictionary<BattleDiceCardModel, List<Page>> variants = new Dictionary<BattleDiceCardModel, List<Page>>();
        private readonly HashSet<BattleDiceCardModel> rejected = new HashSet<BattleDiceCardModel>();
        private readonly HashSet<BattleDiceCardModel> draftPages = new HashSet<BattleDiceCardModel>();

        internal OpponentPlanner(BattleUnitModel owner, int slot)
        {
            this.owner = owner;
            this.slot = slot;
            for (int i = slot; i < owner.speedDiceResult.Count && i < owner.cardSlotDetail.cardAry.Count; i++)
                if (!owner.speedDiceResult[i].breaked && owner.cardSlotDetail.cardAry[i] == null) openDice.Add(i);
            history = History.GetValue(owner, _ => new RoundActions());
            int round = Singleton<StageController>.Instance.RoundTurn;
            if (history.Round != round) { history.Tried.Clear(); history.Round = round; }
            units = BattleObjectManager.instance.GetAliveList();
        }

        internal void Play()
        {
            if (openDice.Count == 0 || owner.cardSlotDetail.cardAry[slot] != null) return;
            for (int i = 0; i < 32 && !owner.IsDead(); i++)
            {
                var hand = owner.allyCardDetail.GetHand();
                var state = new HandActionState(owner, hand);
                otherPages.Clear();
                otherPages.AddRange(owner.personalEgoDetail.GetHand().Where(c => c != null && c.CanAddedEgoCard()));
                otherPages.AddRange(FloorRewards.GetAvailableEgo(owner));
                variants.Clear();
                draftPages.Clear();
                forecast = new OpponentCombatScore(units, owner);
                int light = state.Light - state.ReservedLight;
                var plan = BestAssignment(hand, light, null, null);
                var move = BestHandMove(hand, state, plan.Value);
                if (move != null)
                {
                    history.Mark(move.Page.Card, MoveKey(move));
                    bool done = move.Page.Flips == 0 || OpponentHandActions.CommitFlip(move.Page.Card, move.Page.Flips, move.Page.Face.id);
                    if (done) done = move.Commit();
                    if (done && move.Name != "Burn") Debug.Log("[BEPFTU.SimulationBattle.AI] commit " + HandTrialRunner.DisplayKey(move.Name) + " " + OpponentHandActions.Id(move.Page.Card));
                    continue;
                }
                var chosen = plan.First;
                if (chosen == null) return;
                if (chosen.Flips != 0 && !OpponentHandActions.CommitFlip(chosen.Card, chosen.Flips, chosen.Face.id))
                {
                    rejected.Add(chosen.Card);
                    continue;
                }
                var card = chosen.Card;
                card.owner = owner;
                if (!owner.CheckCardAvailable(card)) { rejected.Add(card); continue; }
                var target = owner.ChangeAttackTarget(card, slot) ?? chosen.Target;
                int targetSlot = owner.ChangeTargetSlot(card, target, slot, chosen.TargetSlot, owner.TeamKill());
                if (targetSlot >= target.speedDiceResult.Count) targetSlot = target.speedDiceResult.Count - 1;
                if (targetSlot < 0 || !LegalTarget(card, target, targetSlot)) { rejected.Add(card); continue; }
                bool instant = card.GetSpec().Ranged == CardRange.Instance;
                owner.cardSlotDetail.AddCard(card, target, targetSlot);
                if (!instant && owner.cardSlotDetail.cardAry[slot]?.card != card)
                {
                    rejected.Add(card);
                    continue;
                }
                Debug.Log("[BEPFTU.SimulationBattle.AI] play " + OpponentHandActions.Id(card) + " slot=" + slot + " target=" + target.index + "/" + targetSlot);
                if (!instant) return;
                rejected.Add(card);
            }
        }

        private HandMove BestHandMove(List<BattleDiceCardModel> hand, HandActionState state, double baseline)
        {
            HandMove best = null;
            for (int i = 0; i < hand.Count; i++)
            {
                var card = hand[i];
                var pages = Variants(card);
                foreach (var page in pages)
                {
                    if (history.Contains(card, "Burn/" + OpponentHandActions.Id(page.Face.id))) continue;
                    if (OpponentHandActions.BurnPreview(page.Face.id, state, out int cost, out var effect))
                    {
                        var burn = new HandMove { Name = "Burn", Effect = effect, Page = page,
                            Commit = () => OpponentHandActions.CommitBurn(owner, card, cost) };
                        Compare(burn, hand, state, baseline, ref best);
                    }
                }
                foreach (var provider in SimulationHandActions.Providers.Values.ToArray())
                {
                    if (history.Contains(card, provider.Id + "/" + OpponentHandActions.Id(card))) continue;
                    try
                    {
                        var effect = provider.Preview(state, i);
                        if (effect == null) continue;
                        var move = new HandMove { Name = provider.Id, Page = pages[0], Effect = effect,
                            Commit = () => provider.Execute(owner, card) };
                        Compare(move, hand, state, baseline, ref best);
                    }
                    catch (Exception e) { Debug.LogWarning("[BEPFTU.SimulationBattle.AI] " + provider.Id + " " + e.Message); }
                }
                // UI observations apply to these physical hand pages, never to a speculative draw.
                foreach (var observed in UnknownHandActions.Options(owner, card))
                {
                    var key = observed.Key;
                    if (observed.Value == null || history.Contains(card, key + "/" + OpponentHandActions.Id(card))) continue;
                    Compare(new HandMove { Name = key, Page = pages[0], Effect = observed.Value,
                        Commit = () => UnknownHandActions.Commit(key, owner, card) }, hand, state, baseline, ref best);
                }
            }
            return best;
        }

        private static string MoveKey(HandMove move) => move.Name + "/" + OpponentHandActions.Id(move.Page.Face.id);

        private void Compare(HandMove move, List<BattleDiceCardModel> hand, HandActionState state, double baseline, ref HandMove best)
        {
            var effect = move.Effect;
            var after = new List<BattleDiceCardModel>(hand);
            var card = move.Page.Card;
            if (effect.Discard) after.Remove(card);
            foreach (var id in effect.LostPages ?? Array.Empty<LorId>())
            {
                int pos = after.FindIndex(c => c != card && c.GetID() == id);
                if (pos >= 0) after.RemoveAt(pos);
            }
            int draw = ProjectGains(after, card, effect, state);
            int light = Math.Max(0, Math.Min(state.MaximumLight, state.Light + effect.Light) - state.ReservedLight);
            move.Value = BestAssignment(after, light, card, effect).Value + effect.Utility + effect.Stagger * 0.45;
            Debug.Log("[BEPFTU.SimulationBattle.AI] trial " + HandTrialRunner.DisplayKey(move.Name) + " " + OpponentHandActions.Id(move.Page.Face.id) +
                " draw=" + draw + " lightDelta=" + effect.Light + " staggerDelta=" + effect.Stagger +
                " score=" + move.Value.ToString("F2") + " baseline=" + baseline.ToString("F2"));
            if (move.Value > baseline + 0.01 && (best == null || move.Value > best.Value)) best = move;
        }

        private int ProjectGains(List<BattleDiceCardModel> after, BattleDiceCardModel card, HandActionEffect effect, HandActionState state)
        {
            if (effect.GainedPages != null)
            {
                // An unknown gesture may create an entirely new page, not draw from this deck.
                var piles = owner.allyCardDetail.GetDeck();
                piles.AddRange(owner.allyCardDetail.Discard());
                foreach (var id in effect.GainedPages)
                {
                    int pos = piles.FindIndex(c => c.GetID() == id);
                    if (pos >= 0)
                    {
                        after.Add(piles[pos]);
                        piles.RemoveAt(pos);
                        continue;
                    }
                    var print = ItemXmlDataList.instance.GetCardItem(id, true);
                    if (print == null) continue;
                    var draft = new BattleDiceCardModel();
                    // A trial-only printed page requires no user mod constructor or draw callbacks.
                    CardPrint(draft) = print;
                    draft.SetCurrentCost(print.Spec.Cost);
                    draftPages.Add(draft);
                    after.Add(draft);
                }
                return effect.GainedPages.Length;
            }
            // This trial reshuffles copies. DeckExtension.Deck/Discard expose the live piles.
            var deck = owner.allyCardDetail.GetDeck();
            var discarded = owner.allyCardDetail.GetDiscarded();
            if (effect.Discard && !effect.Exile) discarded.Add(card);
            if (deck.Count < effect.Draw && discarded.Count > 0)
            {
                // Sample an independent reshuffle without observing or advancing the game's RNG.
                var rng = new System.Random(state.Round * 173 + owner.index);
                for (int i = discarded.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    var tmp = discarded[i]; discarded[i] = discarded[j]; discarded[j] = tmp;
                }
                deck.InsertRange(0, discarded);
            }
            int draw = Math.Max(0, Math.Min(effect.Draw, Math.Min(deck.Count,
                DrawLimit(owner.allyCardDetail) - after.Count)));
            for (int i = 0; i < draw; i++) after.Add(deck[deck.Count - 1 - i]);
            return draw;
        }

        // Multiple-choice knapsack: a physical page can occupy at most one die in one face.
        // For the usual range of speed dice, the state records exactly which dice are filled.
        // For unusually large modded rolls, use the count to avoid an exponential mask table.
        private Plan BestAssignment(List<BattleDiceCardModel> hand, int light, BattleDiceCardModel changed, HandActionEffect effect)
        {
            var states = new Dictionary<Tuple<int, int>, Plan> { [Tuple.Create(0, 0)] = new Plan() };
            double handValue = 0;
            foreach (var card in hand.Concat(otherPages).Where(c => c != null).Distinct())
            {
                if (rejected.Contains(card)) continue;
                var pages = Variants(card);
                if (card == changed && effect != null && (effect.Face != null || effect.CostAfter.HasValue || effect.DiceValueDelta != 0))
                {
                    var print = effect.Face == null ? card.XmlData : ItemXmlDataList.instance.GetCardItem(effect.Face, true);
                    if (print != null)
                    {
                        var projected = MakePage(card, print, effect.Face == null ? 0 : 1);
                        foreach (var die in projected.OnDice)
                        {
                            die.Cost = Math.Max(0, effect.CostAfter ?? die.Cost);
                            die.Score = Math.Max(0, die.Score + effect.DiceValueDelta);
                        }
                        pages = new List<Page> { projected };
                    }
                }
                handValue += Math.Min(20, pages.Max(p => p.Score)) * 0.12;
                var previous = states.ToArray();
                foreach (var faceOption in pages)
                for (int d = 0; d < faceOption.OnDice.Length; d++)
                {
                    var page = faceOption.OnDice[d];
                    if (page.Target == null || page.Cost > light || page.Score <= 0) continue;
                    bool instant = page.Face.Spec.Ranged == CardRange.Instance;
                    foreach (var before in previous)
                    {
                        int occupied = before.Key.Item1;
                        if (!instant)
                        {
                            if (MatchIndividualDice)
                            {
                                int mask = 1 << d;
                                if ((occupied & mask) != 0) continue;
                                occupied |= mask;
                            }
                            else if (++occupied > openDice.Count) continue;
                        }
                        int spent = before.Key.Item2 + page.Cost;
                        if (spent > light) continue;
                        var key = Tuple.Create(occupied, spent);
                        // Prefer filling the current die on near ties; defer when a later die
                        // materially improves the prospective clash.
                        double score = before.Value.Value + page.Score + (!instant && MatchIndividualDice && d == 0 ? 0.5 : 0);
                        if (states.TryGetValue(key, out var used) && used.Value >= score) continue;
                        var first = before.Value.First;
                        if (instant || d == 0 && (first == null || first.Face.Spec.Ranged != CardRange.Instance &&
                            (MatchIndividualDice || page.Score > first.Score))) first = page;
                        states[key] = new Plan { Value = score, First = first };
                    }
                }
            }
            var best = new Plan { Value = double.MinValue };
            foreach (var pair in states)
            {
                double score = pair.Value.Value + handValue + (light - pair.Key.Item2) * 0.45;
                if (score > best.Value) best = new Plan { Value = score, First = pair.Value.First };
            }
            return best;
        }

        private List<Page> Variants(BattleDiceCardModel card)
        {
            if (variants.TryGetValue(card, out var result)) return result;
            result = new List<Page> { MakePage(card, card.XmlData, 0) };
            // The Tab action is offered only on physical pages in the normal hand.
            if (!card.XmlData.IsFloorEgo() && !card.XmlData.IsPersonal())
                foreach (var face in OpponentHandActions.Faces(card))
                {
                    var option = MakePage(card, face, result.Count);
                    Debug.Log("[BEPFTU.SimulationBattle.AI] trial Flip " + OpponentHandActions.Id(card) + " -> " +
                        OpponentHandActions.Id(face.id) + " score=" + option.Score.ToString("F2") + " current=" + result[0].Score.ToString("F2"));
                    result.Add(option);
                }
            variants.Add(card, result);
            return result;
        }

        private Page MakePage(BattleDiceCardModel card, DiceCardXmlInfo face, int flips)
        {
            int count = MatchIndividualDice && face.Spec.Ranged != CardRange.Instance ? openDice.Count : 1;
            var choices = new Page[count];
            for (int i = 0; i < count; i++) choices[i] = ForDie(card, face, flips, openDice[i]);
            choices[0].OnDice = choices;
            return choices[0];
        }

        private Page ForDie(BattleDiceCardModel card, DiceCardXmlInfo face, int flips, int die)
        {
            var page = new Page { Card = card, Face = face, Flips = flips,
                Cost = Math.Max(0, card.GetCost() + face.Spec.Cost - card.GetOriginCost()) };
            if (face.Spec.emotionLimit > owner.emotionDetail.EmotionLevel) return page;
            // Card-specific predicates such as OnChooseCard are checked again after flipping.
            if (die == slot && flips == 0 && !draftPages.Contains(card) && page.Cost <= owner.PlayPoint - owner.cardSlotDetail.ReservedPlayPoint &&
                !owner.CheckCardAvailable(card)) return page;
            foreach (var target in units)
            {
                for (int i = 0; i < target.speedDiceResult.Count && i < target.cardSlotDetail.cardAry.Count; i++)
                {
                    if (flips == 0 ? !LegalTarget(card, target, i) : target.faction == owner.faction || !target.IsTargetable(owner) ||
                        i == target.speedDiceResult.Count - 1 && !target.IsTargetable_theLast()) continue;
                    double score = forecast.Calculate(owner, die, face, target, i);
                    if (score <= page.Score) continue;
                    page.Target = target;
                    page.TargetSlot = i;
                    page.Score = score;
                }
            }
            return page;
        }

        private bool LegalTarget(BattleDiceCardModel card, BattleUnitModel target, int i)
        {
            if (i < 0 || i >= target.speedDiceResult.Count || i >= target.cardSlotDetail.cardAry.Count) return false;
            if (i == target.speedDiceResult.Count - 1 && !target.IsTargetable_theLast()) return false;
            if (!card.IsOnlyAllyUnit()) return BattleUnitModel.IsTargetableUnit(card, owner, target, i);
            // The player UI hardcodes Faction.Player for an ally-only page.
            var fixedTargets = owner.GetFixedTargets();
            return target.faction == owner.faction && (target != owner || card.IsTargetableSelf()) &&
                card.IsValidTarget(owner, card, target) && target.IsTargetable(owner) &&
                (fixedTargets.Count == 0 || fixedTargets.Contains(target));
        }
    }
}
