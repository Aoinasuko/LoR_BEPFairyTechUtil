using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace BEPKeywordSet
{
    // The game resolves an exchange before playing its animations. Keep each
    // individual flip immutable so a rerolled die can display its earlier result.
    internal sealed class Coin_Event
    {
        internal long SceneId { get; }
        internal long Sequence { get; }
        internal Faction Side { get; }
        internal bool Heads { get; }
        internal bool Resonance { get; }
        internal int Printed { get; }
        internal int Bonus { get; }
        internal int Delta { get; }
        internal int BaseBeforeBonus { get; }
        internal int HeadsAfter { get; }
        internal int PositiveAfter { get; }

        internal Coin_Event(long sceneId, long sequence, Faction side, bool heads, bool resonance,
            int printed, int bonus, int previousValue, int headsAfter, int positiveAfter)
        {
            SceneId = sceneId;
            Sequence = sequence;
            Side = side;
            Heads = heads;
            Resonance = resonance;
            Printed = printed;
            Bonus = bonus;
            Delta = heads ? Coin_Runtime.SaturatingAdd(printed, bonus) : 0;
            BaseBeforeBonus = Coin_Runtime.SaturatingAdd(previousValue, heads ? printed : 0);
            HeadsAfter = headsAfter;
            PositiveAfter = positiveAfter;
        }
    }

    internal static class Coin_Scene
    {
        private sealed class Score
        {
            internal int Heads;
            internal int Positive;
            internal long LastSpend;
        }

        private sealed class PageTally
        {
            internal BattleCardTotalResult Log;
            internal int Heads;
            internal int Tails;
        }

        private static readonly Score Players = new Score();
        private static readonly Score Enemies = new Score();
        private static readonly Dictionary<BattlePlayingCardDataInUnitModel, PageTally> Pages =
            new Dictionary<BattlePlayingCardDataInUnitModel, PageTally>();
        private static long nextSequence;
        internal static long SceneId { get; private set; }

        private static Score GetSide(Faction side) => side == Faction.Player ? Players : Enemies;
        internal static long LastSpendSequence(Faction side) => GetSide(side).LastSpend;

        internal static void GetScore(Faction side, out int heads, out int positive)
        {
            var score = GetSide(side);
            heads = score.Heads;
            positive = score.Positive;
        }

        internal static void Begin(BattlePlayingCardDataInUnitModel card)
        {
            var log = card?.owner?.battleCardResultLog;
            if (log == null || log.playingCard != card) return;
            if (!Pages.TryGetValue(card, out var page))
                Pages.Add(card, page = new PageTally());
            page.Log = log;
        }

        internal static bool IsLivePage(BattlePlayingCardDataInUnitModel card) =>
            card?.owner != null && Pages.TryGetValue(card, out var page) && page.Log != null &&
            page.Log == card.owner.battleCardResultLog;

        internal static bool IsLiveDie(BattleDiceBehavior die)
        {
            var card = die?.card;
            // Summation defense rolls its actual queued dice without promoting them to currentBehavior.
            return IsLivePage(card) && (card.currentBehavior == die || card.cardBehaviorQueue.Contains(die));
        }

        internal static Coin_Event Record(BattleDiceBehavior die, bool heads, int printed, bool resonance, int previousValue)
        {
            var card = die.card;
            var side = card.owner.faction;
            var score = GetSide(side);
            int bonus = heads && resonance ? score.Positive : 0;
            long sequence = 0;
            if (IsLiveDie(die))
            {
                var page = Pages[card];
                sequence = ++nextSequence;
                if (heads)
                {
                    page.Heads++;
                    score.Heads = Coin_Runtime.SaturatingAdd(score.Heads, 1);
                    if (resonance)
                    {
                        score.Positive = 0;
                        score.LastSpend = sequence;
                    }
                    else score.Positive = Coin_Runtime.SaturatingAdd(score.Positive, Math.Max(0, printed));
                }
                else page.Tails++;
            }
            return new Coin_Event(SceneId, sequence, side, heads, resonance, printed, bonus, previousValue, score.Heads, score.Positive);
        }

        internal static void Finish(BattlePlayingCardDataInUnitModel card)
        {
            if (card == null || !Pages.TryGetValue(card, out var page)) return;
            Pages.Remove(card);
            Coin_PageOverrides.EndPlay(card);
            if (page.Heads == 0 && page.Tails == 0) return;
            var type = page.Heads >= page.Tails ? EmotionCoinType.Positive : EmotionCoinType.Negative;
            int gained = card.owner.emotionDetail.CreateEmotionCoin(type, 1);
            var log = card.owner.battleCardResultLog;
            if (gained > 0 && log?.playingCard == card) log.AddEmotionCoin(type, gained);
        }

        private static void FinishRemaining()
        {
            if (Pages.Count == 0) return;
            // The native ending can skip a pending page after a stagger, death or forced transition.
            foreach (var card in new List<BattlePlayingCardDataInUnitModel>(Pages.Keys)) Finish(card);
        }

        internal static void Reset()
        {
            Pages.Clear();
            Players.Heads = Players.Positive = Enemies.Heads = Enemies.Positive = 0;
            Players.LastSpend = Enemies.LastSpend = 0;
            nextSequence = 0;
            SceneId++;
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnUseCard_before))]
        private static class Patch_Use
        {
            private static void Prefix(BattlePlayingCardDataInUnitModel __instance) => Begin(__instance);
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnEndBattle))]
        private static class Patch_PageEnd
        {
            private static void Postfix(BattlePlayingCardDataInUnitModel curCard) => Finish(curCard);
        }

        [HarmonyPatch(typeof(StageController), nameof(StageController.OnEndFarAreaPlay))]
        private static class Patch_AreaEnd
        {
            private static void Prefix(List<BattlePlayingCardDataInUnitModel> victimsCards)
            {
                foreach (var victim in Singleton<BattleFarAreaPlayManager>.Instance.victims)
                {
                    var card = victim.playingCard;
                    if (card == null || !Pages.TryGetValue(card, out var page)) continue;
                    if (card.isDestroyed || victimsCards.Contains(card)) Finish(card);
                    else page.Log = null; // Its surviving dice can still play the same page later.
                }
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.DestroyPlayingCard))]
        private static class Patch_PendingDestruction
        {
            private static void Postfix(BattlePlayingCardDataInUnitModel __instance)
            {
                if (Pages.TryGetValue(__instance, out var page) && page.Log == null) Finish(__instance);
            }
        }

        [HarmonyPatch]
        private static class Patch_PendingPages
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleUnitModel), nameof(BattleUnitModel.OnRoundEnd_before));
                yield return AccessTools.Method(typeof(StageController), nameof(StageController.EndBattle));
            }

            private static void Prefix() => FinishRemaining();
        }

        [HarmonyPatch(typeof(StageController), "RoundEndPhase_ExpandMap")]
        private static class Patch_EndScene
        {
            private static void Postfix(bool __result)
            {
                if (!__result) return;
                FinishRemaining();
                Reset();
            }
        }

        [HarmonyPatch(typeof(StageController), nameof(StageController.StartBattle))]
        private static class Patch_StartWave
        {
            private static void Prefix() => Reset();
        }
    }
}
