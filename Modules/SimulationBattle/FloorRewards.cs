using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    // Floor E.G.O in the base game lives in a single player-owned collection.
    // Each guest wave needs its own physical copies, including their reservation and cooldown.
    internal sealed class FloorRewards
    {
        private enum EgoStatus { Ready, Reserved, Recharging }

        private static readonly ConditionalWeakTable<StageWaveModel, FloorRewards> ByWave =
            new ConditionalWeakTable<StageWaveModel, FloorRewards>();
        private readonly HashSet<EmotionCardXmlInfo> abnormalities = new HashSet<EmotionCardXmlInfo>();
        private readonly Dictionary<BattleDiceCardModel, EgoStatus> ego = new Dictionary<BattleDiceCardModel, EgoStatus>();

        private static FloorRewards Current
        {
            get
            {
                if (!Reception.Active) return null;
                var wave = Singleton<StageController>.Instance.GetCurrentWaveModel();
                return wave != null && ByWave.TryGetValue(wave, out var state) ? state : null;
            }
        }

        internal static List<BattleDiceCardModel> GetAvailableEgo(BattleUnitModel owner)
        {
            var hand = new List<BattleDiceCardModel>();
            var state = Current;
            if (state == null || !Reception.IsOpponent(owner)) return hand;
            foreach (var item in state.ego)
            {
                if (item.Value != EgoStatus.Ready || item.Key.exhaust) continue;
                item.Key.owner = owner;
                hand.Add(item.Key);
            }
            return hand;
        }

        internal static void Resolve(StageWaveModel wave)
        {
            if (!Reception.Active || wave == null) return;
            var team = wave.team;
            var units = BattleObjectManager.instance.GetAliveList(Faction.Enemy).FindAll(x => !x.IsExtinction());
            var opposingUnits = BattleObjectManager.instance.GetAliveList(Faction.Player);
            if (units.Count == 0 || opposingUnits.Count == 0) return;
            var floor = Reception.Stage;
            var state = ByWave.GetValue(wave, _ => new FloorRewards());
            var level = Math.Min(5, team.emotionLevel);
            while (team.currentSelectEmotionLevel <= level)
            {
                int rank = team.currentSelectEmotionLevel++;
                state.PickAbnormality(floor, rank, team, units, opposingUnits);
                // Vanilla awards one E.G.O pick at each of III, IV and V on a realized floor.
                // The enemy team's built-in egoSelectionPoint reads the player's floor instead.
                if (rank >= 3 && floor.FloorLevel >= 6)
                    state.PickEgo(floor, rank, units, opposingUnits.Count);
            }
            team.egoSelectionPoint = 0;
        }

        private void PickAbnormality(SparringStage floor, int rank, EmotionBattleTeamModel team,
            List<BattleUnitModel> units, List<BattleUnitModel> opposingUnits)
        {
            int tier = rank <= 2 ? 1 : rank <= 4 ? 2 : 3;
            int positive = team.GetTotalPositiveCoin(), negative = team.GetTotalNegativeCoin();
            float bias = positive + negative == 0 ? 0.5f : (positive - negative) / (float)(positive + negative);
            float scaled = bias / ((11 - rank) / 10f);
            int center = Math.Abs(scaled) < 0.1f ? 0 : Math.Sign(scaled) * (Math.Abs(scaled) < 0.3f ? 1 : 2);
            // The floor offers the three closest emotion rates, breaking ties at random.
            var offers = floor.Abnormalities.Where(x => x.EmotionLevel == tier)
                .Where(x => !abnormalities.Contains(x))
                .OrderBy(x => Math.Abs(x.EmotionRate - center)).ThenBy(x => UnityEngine.Random.value).Take(3);
            EmotionCardXmlInfo best = null;
            BattleUnitModel recipient = null;
            float bestScore = float.NegativeInfinity;
            foreach (var page in offers)
            {
                if (page.TargetType == EmotionTargetType.SelectOne)
                {
                    foreach (var unit in units)
                    {
                        float score = Utility(page, unit);
                        if (score <= bestScore) continue;
                        bestScore = score;
                        best = page;
                        recipient = unit;
                    }
                }
                else
                {
                    float score = units.Sum(x => Utility(page, x));
                    if (page.TargetType == EmotionTargetType.AllIncludingEnemy)
                        score -= opposingUnits.Sum(x => Utility(page, x));
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = page;
                    recipient = null;
                }
            }
            if (best == null) return;
            abnormalities.Add(best);
            if (recipient != null) recipient.emotionDetail.ApplyEmotionCard(best, true);
            else
            {
                for (int i = 0; i < units.Count; i++) units[i].emotionDetail.ApplyEmotionCard(best, i == 0);
                if (best.TargetType == EmotionTargetType.AllIncludingEnemy)
                    foreach (var unit in opposingUnits) unit.emotionDetail.ApplyEmotionCard(best);
            }
            var name = Singleton<AbnormalityCardDescXmlList>.Instance.GetAbnormalityCard(best.Name)?.cardName;
            EnemyRewardNotice.Show(string.IsNullOrWhiteSpace(name) || name == "Not found" ? best.Name : name);
            Debug.Log("[BEPFTU.SimulationBattle] " + floor.Floor + " emotion " + rank + " abnormality " + best.Name);
        }

        private static float Utility(EmotionCardXmlInfo page, BattleUnitModel unit)
        {
            var preview = FloorRewardAbility.Create(page, unit);
            var stats = preview.GetStatBonus();
            float remaining = unit.hp / Math.Max(1, unit.MaxHp);
            int actions = unit.speedDiceResult == null ? 1 : Math.Max(1, unit.speedDiceResult.Count(x => !x.breaked));
            float score = actions * (0.5f + remaining) + stats.dmgAdder * actions + stats.breakAdder * actions * 0.7f;
            score += unit.hp * stats.hpRate / 100f + unit.breakDetail.breakGauge * stats.breakRate / 100f;
            score += stats.hpAdder + stats.breakGageAdder * 0.7f;
            score += preview.MaxPlayPointAdder() * 2 + preview.GetSpeedDiceAdder() * 1.5f;
            return score;
        }

        private void PickEgo(SparringStage floor, int rank, List<BattleUnitModel> units, int targetCount)
        {
            int light = units.Max(x => x.PlayPoint);
            var offers = floor.Ego
                .Where(x => !ego.Keys.Any(card => card.GetID() == x.CardId))
                .OrderBy(x => UnityEngine.Random.value).Take(3)
                .Select(x => ItemXmlDataList.instance.GetCardItem(x.CardId))
                .Where(x => x != null && x.IsFloorEgo());
            var pick = offers.OrderByDescending(x => EgoUtility(x, targetCount, light)).FirstOrDefault();
            if (pick == null) return;
            var selected = BattleDiceCardModel.CreatePlayingCard(pick);
            selected.SetMaxCooltime();
            selected.SetCurrentCostMax();
            ego.Add(selected, EgoStatus.Ready);
            var name = pick.Name;
            if (string.IsNullOrWhiteSpace(name))
                name = Singleton<BattleCardDescXmlList>.Instance.GetCardDesc(pick.TextId)?.cardName;
            EnemyRewardNotice.Show(string.IsNullOrWhiteSpace(name) ? pick.id.ToString() : name);
            Util.PreLoadPrefab("EGOs/[Prefab]" + selected.GetSkin());
            Util.PreLoadPrefab("CreatureMaps/CreatureMap_" + selected.GetMap());
            Debug.Log("[BEPFTU.SimulationBattle] " + floor.Floor + " emotion " + rank + " EGO acquired " + selected.GetID());
        }

        private static float EgoUtility(DiceCardXmlInfo card, int targetCount, int light)
        {
            var range = card.Spec.Ranged;
            int targets = range == CardRange.FarArea || range == CardRange.FarAreaEach ? targetCount : 1;
            float roll = card.DiceBehaviourList.Sum(x => (x.Min + x.Dice) * 0.5f);
            return roll * targets / (1f + card.Spec.Cost * 0.15f) - Math.Max(0, card.Spec.Cost - light) * 3f;
        }

        // This runs after the base game updates both teams' emotion and before the player's choice UI.
        [HarmonyPatch(typeof(StageController), "RoundEndPhase_ExpandMap")]
        private static class RoundEnd
        {
            private static void Postfix(StageController __instance, bool __result)
            {
                if (!Reception.Active || !__result) return;
                var state = Current;
                if (state != null)
                {
                    foreach (var card in state.ego.Keys.ToList())
                        if (state.ego[card] == EgoStatus.Reserved || card.CanAddedEgoCard())
                        {
                            state.ego[card] = EgoStatus.Ready;
                            card.owner = null;
                        }
                }
                Resolve(__instance.GetCurrentWaveModel());
            }
        }

        [HarmonyPatch(typeof(StageWaveModel), "PickRandomEmotionCard")]
        private static class GuestEmotionPick
        {
            private static bool Prefix() => !Reception.Active;
        }

        [HarmonyPatch(typeof(BattleUnitEmotionDetail), "Reset")]
        private static class MaxEmotionLevel
        {
            private static void Postfix(BattleUnitEmotionDetail __instance, BattleUnitModel ____self)
            {
                if (!Reception.IsOpponent(____self)) return;
                int limit = (Reception.Floor == SephirahType.Binah || Reception.Floor == SephirahType.Hokma)
                    ? 5 : Math.Min(5, Reception.Stage.FloorLevel);
                __instance.SetMaxEmotionLevel(limit);
            }
        }

        // The base game updates personal and floor recharge only for Faction.Player. This helper is
        // called once from CreateEmotionCoin, before the individual emotion-level cap is checked.
        [HarmonyPatch(typeof(BattleUnitEmotionDetail), "GetEmotionCoinAdder")]
        private static class Recharge
        {
            private static void Postfix(BattleUnitModel ____self, int defaultCount, int __result)
            {
                if (!Reception.IsOpponent(____self)) return;
                int count = defaultCount + __result;
                ____self.personalEgoDetail.AddEgoCoolTime(count);
                var state = Current;
                if (state == null || state.ego.Count == 0) return;
                int living = Math.Max(1, BattleObjectManager.instance.GetAliveList(Faction.Enemy).Count);
                foreach (var item in state.ego)
                    if (item.Value == EgoStatus.Recharging) item.Key.AddCoolTime(count / (float)living);
            }
        }

        [HarmonyPatch(typeof(SpecialCardListModel), "UseCard")]
        private static class Reserve
        {
            private static bool Prefix(BattleDiceCardModel card)
            {
                var state = Current;
                if (state == null || !state.ego.ContainsKey(card)) return true;
                if (state.ego[card] == EgoStatus.Ready) state.ego[card] = EgoStatus.Reserved;
                return false;
            }
        }

        [HarmonyPatch(typeof(SpecialCardListModel), "ReturnCardToHand")]
        private static class CancelReservation
        {
            private static bool Prefix(BattleUnitModel unit, BattleDiceCardModel appliedCard)
            {
                var state = Current;
                if (state == null || !state.ego.ContainsKey(appliedCard)) return true;
                if (state.ego[appliedCard] == EgoStatus.Reserved)
                {
                    unit.cardSlotDetail.ReserveCost(-appliedCard.GetCost());
                    state.ego[appliedCard] = EgoStatus.Ready;
                    appliedCard.owner = null;
                }
                return false;
            }
        }

        [HarmonyPatch(typeof(SpecialCardListModel), "SpendCard")]
        private static class Spend
        {
            private static bool Prefix(BattleDiceCardModel card, ref bool __result)
            {
                var state = Current;
                if (state == null || !state.ego.ContainsKey(card)) return true;
                __result = state.ego[card] == EgoStatus.Reserved;
                if (__result)
                {
                    state.ego[card] = EgoStatus.Recharging;
                    card.ResetCoolTime();
                    Debug.Log("[BEPFTU.SimulationBattle] EGO spent " + card.GetID());
                }
                return false;
            }
        }
    }
}
