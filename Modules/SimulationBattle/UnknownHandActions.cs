using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeviceOfHermes;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    [HarmonyPatch(typeof(StageController), "ApplyEnemyCardPhase")]
    internal static class UnknownHandActions
    {
        private sealed class Hand
        {
            internal BattleUnitModel Owner;
            internal List<BattleDiceCardModel> Cards;
            internal List<LorId> Faces;
            internal List<int> Costs;
            internal int Light;
            internal bool Same()
            {
                if (Owner.IsDead() || Light != Owner.PlayPoint - Owner.cardSlotDetail.ReservedPlayPoint ||
                    !Cards.SequenceEqual(Owner.allyCardDetail.Hand())) return false;
                for (int i = 0; i < Cards.Count; i++)
                    if (Cards[i].GetCost() != Costs[i] || Cards[i].GetID() != Faces[i]) return false;
                return true;
            }
        }

        private static StageModel stage;
        private static int scene;
        private static bool waiting;
        private static float started;
        private static TextMeshProUGUI status;
        private static readonly Dictionary<int, Hand> hands = new Dictionary<int, Hand>();
        private static readonly Dictionary<BattleDiceCardModel, List<KeyValuePair<string, HandActionEffect>>> results =
            new Dictionary<BattleDiceCardModel, List<KeyValuePair<string, HandActionEffect>>>();

        // A frame can yield here while the child player evaluates the hands. No Unity
        // API is called off-thread and the game hasn't opened player input for the scene yet.
        private static bool Prefix(StageController __instance)
        {
            if (!Reception.Active) return true;
            try
            {
                if (stage != __instance.GetStageModel() || scene != __instance.RoundTurn)
                {
                    Clear();
                    stage = __instance.GetStageModel();
                    scene = __instance.RoundTurn;
                    var keys = InteractionDiscovery.Keys.Distinct().ToArray();
                    if (keys.Length == 0) return true;
                    foreach (var unit in Faction.Enemy.GetAlives().Where(Reception.IsOpponent))
                    {
                        // Keep a snapshot to detect changes while the trial player is running.
                        var cards = unit.allyCardDetail.GetHand();
                        if (cards.Count == 0 || unit.IsBreakLifeZero() || unit.IsKnockout()) continue;
                        hands[unit.index] = new Hand { Owner = unit, Cards = cards, Faces = cards.Select(c => c.GetID()).ToList(),
                            Costs = cards.Select(c => c.GetCost()).ToList(), Light = unit.PlayPoint - unit.cardSlotDetail.ReservedPlayPoint };
                    }
                    if (hands.Count == 0) return true;
                    using (var bytes = new MemoryStream())
                    using (var writer = new BinaryWriter(bytes))
                    {
                        int trials = hands.Values.Sum(h => h.Cards.Count) * keys.Length;
                        writer.Write(trials);
                        foreach (var h in hands.Values)
                            for (int i = 0; i < h.Cards.Count; i++)
                                foreach (string key in keys)
                                {
                                    writer.Write(h.Owner.index); writer.Write(i); writer.Write(key);
                                }
                        Debug.Log("[BEPFTU.SimulationBattle.Trial] testing " + trials + " hand inputs in scene " + scene);
                        started = Time.realtimeSinceStartup;
                        waiting = true;
                        TrialWorkerClient.Begin(hands.Values.First().Owner, bytes.ToArray());
                    }
                }
                if (!waiting) return true;
                if (!TrialWorkerClient.TryRead(out var response, out var error))
                {
                    float elapsed = Time.realtimeSinceStartup - started;
                    if (elapsed > .7f && status == null) ShowStatus();
                    if (elapsed < 50f) return false;
                    TrialWorkerClient.Stop();
                    error = "Timed out waiting for the trial player.";
                }
                HideStatus();
                waiting = false;
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning("[BEPFTU.SimulationBattle.Trial] " + error);
                else
                {
                    foreach (var row in HandTrialRunner.Decode(response))
                    {
                        if (!hands.TryGetValue(row.Unit, out var hand) || row.Slot < 0 || row.Slot >= hand.Cards.Count) continue;
                        var card = hand.Cards[row.Slot];
                        if (!results.TryGetValue(card, out var options)) results.Add(card, options = new List<KeyValuePair<string, HandActionEffect>>());
                        options.Add(new KeyValuePair<string, HandActionEffect>(row.Key, row.Effect));
                        Debug.Log("[BEPFTU.SimulationBattle.Trial] observed " + HandTrialRunner.DisplayKey(row.Key) + " on " + card.GetID() +
                            " cost=" + row.Effect.CostAfter + " light=" + row.Effect.Light + " draw=" + row.Effect.Draw);
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                HideStatus();
                waiting = false;
                Debug.LogWarning("[BEPFTU.SimulationBattle.Trial] " + ex);
                return true;
            }
        }

        internal static IEnumerable<KeyValuePair<string, HandActionEffect>> Options(BattleUnitModel owner, BattleDiceCardModel card)
        {
            if (results.TryGetValue(card, out var options) && hands.TryGetValue(owner.index, out var hand) &&
                hand.Owner == owner && hand.Same()) return options;
            return Enumerable.Empty<KeyValuePair<string, HandActionEffect>>();
        }

        internal static bool Commit(string key, BattleUnitModel owner, BattleDiceCardModel card)
        {
            if (!Options(owner, card).Any(pair => pair.Key == key)) return false;
            bool handled = HandTrialRunner.Replay(key, owner, card);
            results.Remove(card);
            return handled;
        }

        private static void ShowStatus()
        {
            var hud = SingletonBehavior<BattleManagerUI>.Instance;
            if (!hud) return;
            var native = hud.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(x => x.font && x.canvas);
            if (!native) return;
            var canvas = native.canvas.rootCanvas;
            var obj = new GameObject("FloorSparringThinking", typeof(RectTransform));
            obj.transform.SetParent(canvas.transform, false);
            status = obj.AddComponent<TextMeshProUGUI>();
            status.font = native.font;
            status.fontSharedMaterial = native.fontSharedMaterial;
            status.color = new Color(1f, .83f, .56f);
            status.alignment = TextAlignmentOptions.Center;
            status.raycastTarget = false;
            status.text = TextDataModel.CurrentLanguage == "jp" ? "相手が手札の操作を検討中…" : "Opponent is testing hand actions…";
            status.fontSize = 28;
            var rt = status.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, 1);
            rt.pivot = new Vector2(.5f, 1);
            rt.sizeDelta = new Vector2(650, 55);
            rt.anchoredPosition = new Vector2(0, -80);
        }

        private static void HideStatus()
        {
            if (status) UnityEngine.Object.Destroy(status.gameObject);
            status = null;
        }

        internal static void Clear()
        {
            waiting = false;
            HideStatus();
            stage = null;
            hands.Clear();
            results.Clear();
        }
    }
}
