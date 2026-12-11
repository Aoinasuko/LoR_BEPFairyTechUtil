using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class ExtendedHand_Scripts
    {
        private static ConditionalWeakTable<BattleUnitModel, Dictionary<string, BEPExtraHand_Base>> instances =
            new ConditionalWeakTable<BattleUnitModel, Dictionary<string, BEPExtraHand_Base>>();
        private static readonly HashSet<string> reported = new HashSet<string>();
        private static readonly Queue<(BattleUnitModel owner, BattleDiceCardModel page, string from, string to)> transfers =
            new Queue<(BattleUnitModel, BattleDiceCardModel, string, string)>();
        private static bool dispatchingTransfers;

        private static BEPExtraHand_Base Get(BattleUnitModel owner, ExtendedHand_Definition hand)
        {
            if (owner == null || hand?.ScriptType == null) return null;
            var unit = instances.GetOrCreateValue(owner);
            if (unit.TryGetValue(hand.Id, out var instance)) return instance;
            try
            {
                instance = (BEPExtraHand_Base)Activator.CreateInstance(hand.ScriptType);
                instance.Owner = owner;
                instance.HandId = hand.Id;
            }
            catch (Exception error) { Report(hand.Id, "constructor", error); }
            unit.Add(hand.Id, instance);
            return instance;
        }

        private static void Report(string hand, string callback, Exception error)
        {
            string source = hand + " / " + callback;
            if (reported.Add(source)) Debug.LogWarning("[BEPKeywordSet] " + source + ": " + error);
        }

        internal static void ForEach(BattleUnitModel owner, Action<BEPExtraHand_Base> callback, string name)
        {
            foreach (var hand in ExtendedHand_Catalog.All)
            {
                var instance = Get(owner, hand);
                if (instance == null) continue;
                try { callback(instance); }
                catch (Exception error) { Report(hand.Id, name, error); }
            }
        }

        // A move hook can transfer the same page again. Deliver each committed move/arrival
        // pair in order, including that second transfer, before returning to the game.
        internal static void Transferred(BattleUnitModel owner, BattleDiceCardModel page, string from, string to)
        {
            transfers.Enqueue((owner, page, from, to));
            if (dispatchingTransfers) return;
            dispatchingTransfers = true;
            try
            {
                while (transfers.Count > 0)
                {
                    var move = transfers.Dequeue();
                    try { Get(move.owner, ExtendedHand_Catalog.Find(move.from))?.OnPageMoved(move.page); }
                    catch (Exception error) { Report(move.from, nameof(BEPExtraHand_Base.OnPageMoved), error); }
                    try { Get(move.owner, ExtendedHand_Catalog.Find(move.to))?.OnPageAdded(move.page); }
                    catch (Exception error) { Report(move.to, nameof(BEPExtraHand_Base.OnPageAdded), error); }
                }
            }
            finally { dispatchingTransfers = false; }
        }

        internal static void Used(BattleUnitModel owner, string id, BattleDiceCardModel page)
        {
            try { Get(owner, ExtendedHand_Catalog.Find(id))?.OnPageUsed(page); }
            catch (Exception error) { Report(id, nameof(BEPExtraHand_Base.OnPageUsed), error); }
        }

        internal static void DrawPage(BattleUnitModel owner, string handId, BattleDiceCardModel page, ExtendedHand_PageVisual visual)
        {
            try { Get(owner, ExtendedHand_Catalog.Find(handId))?.OnDrawPage(page, visual); }
            catch (Exception error) { Report(handId, nameof(BEPExtraHand_Base.OnDrawPage), error); }
        }

        internal static void Reset()
        {
            instances = new ConditionalWeakTable<BattleUnitModel, Dictionary<string, BEPExtraHand_Base>>();
            transfers.Clear();
            reported.Clear();
        }
    }
}
