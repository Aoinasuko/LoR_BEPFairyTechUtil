using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeviceOfHermes;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    // Position identifies the same physical page across independent reconstructions of a snapshot.
    // The host retains a real object reference and checks its current hand before applying an observation.
    internal sealed class TrialRow
    {
        internal int Unit, Slot;
        internal string Key;
        internal HandActionEffect Effect;
    }

    internal static class HandTrialRunner
    {
        private const char NextGesture = '\u001f';
        private sealed class Trial
        {
            internal int Unit, Slot;
            internal string Key;
        }

        internal static bool Replay(string key, BattleUnitModel actor, BattleDiceCardModel card)
        {
            foreach (var item in key.Split(NextGesture))
                if (actor.IsDead() || !InteractionDiscovery.Invoke(item, actor, card)) return false;
            return true;
        }

        internal static string DisplayKey(string key) => key.Replace(NextGesture.ToString(), " -> ");

        internal static byte[] Run(Func<BattleUnitModel> reset, byte[] request)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var resetTime = new System.Diagnostics.Stopwatch();
            Action restore = () => {
                resetTime.Start();
                try { reset(); } finally { resetTime.Stop(); }
            };
            var entries = new List<TrialRow>();
            var warned = new HashSet<string>();
            var trials = new List<Trial>();
            using (var reader = new BinaryReader(new MemoryStream(request, false)))
            {
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++) trials.Add(new Trial {
                    Unit = reader.ReadInt32(), Slot = reader.ReadInt32(), Key = reader.ReadString() });
            }
            int extraResets = 0;
            foreach (var group in trials.GroupBy(t => Tuple.Create(t.Unit, t.Slot)))
            {
                var changing = new List<TrialRow>();
                var repeats = 0;
                foreach (var t in group)
                {
                    try
                    {
                        restore();
                        var units = BattleObjectManager.instance.GetAliveList();
                        var actor = units.First(u => u.faction == Faction.Enemy && u.index == t.Unit);
                        var card = actor.allyCardDetail.Hand()[t.Slot];
                        var before = new Observation(actor, card, units);
                        if (!InteractionDiscovery.Invoke(t.Key, actor, card)) continue;
                        var middle = new Observation(actor, card, units);
                        var effect = before.Difference(middle);
                        if (effect == null) continue;
                        var row = new TrialRow { Unit = t.Unit, Slot = t.Slot, Key = t.Key, Effect = effect };
                        entries.Add(row);
                        if (effect.Discard || actor.IsDead()) continue;
                        changing.Add(row);
                        // A repeat can be evaluated against the first result without another restore.
                        if (repeats++ < 3 && InteractionDiscovery.Invoke(t.Key, actor, card))
                            RecordSecond(entries, t, t.Key, before, middle, new Observation(actor, card, units));
                    }
                    catch (Exception ex)
                    {
                        if (warned.Add(t.Key))
                            Debug.LogWarning("[BEPFTU.SimulationBattle.Trial] " + t.Key + " " + ex.GetBaseException());
                    }
                }
                // Prefer a face change and a different physical input. Include keys which had no
                // effect on the original face: the new face is allowed to expose another action.
                int cardResets = 0;
                foreach (var row in changing.OrderByDescending(r => r.Effect.Face != null))
                {
                    var first = new Trial { Unit = row.Unit, Slot = row.Slot, Key = row.Key };
                    var nextKeys = group.Select(t => t.Key).Where(k => k != first.Key)
                        .OrderBy(k => SameInput(k, first.Key))
                        .ThenByDescending(k => changing.Any(r => r.Key == k))
                        .ThenByDescending(k => SameWidgetState(k, first.Key));
                    foreach (var key in nextKeys.Take(2))
                    {
                        if (cardResets >= 3 || extraResets >= 24) break;
                        cardResets++;
                        extraResets++;
                        try
                        {
                            restore();
                            var units = BattleObjectManager.instance.GetAliveList();
                            var actor = units.First(u => u.faction == Faction.Enemy && u.index == row.Unit);
                            var card = actor.allyCardDetail.Hand()[row.Slot];
                            var before = new Observation(actor, card, units);
                            if (!InteractionDiscovery.Invoke(first.Key, actor, card) || actor.IsDead()) continue;
                            var middle = new Observation(actor, card, units);
                            if (before.Difference(middle) != null && InteractionDiscovery.Invoke(key, actor, card))
                                RecordSecond(entries, first, key, before, middle, new Observation(actor, card, units));
                        }
                        catch (Exception ex)
                        {
                            if (warned.Add(key)) Debug.LogWarning("[BEPFTU.SimulationBattle.Trial] " + key + " " + ex.GetBaseException());
                        }
                    }
                    if (cardResets >= 3 || extraResets >= 24) break;
                }
            }
            Debug.Log("[BEPFTU.SimulationBattle.Trial] " + trials.Count + " inputs, " + extraResets + " extra branches, " +
                entries.Count + " observations in " + timer.ElapsedMilliseconds + " ms (restoring " +
                resetTime.ElapsedMilliseconds + " ms)");
            using (var bytes = new MemoryStream())
            using (var writer = new BinaryWriter(bytes))
            {
                writer.Write(entries.Count);
                foreach (var entry in entries)
                {
                    writer.Write(entry.Unit); writer.Write(entry.Slot); writer.Write(entry.Key);
                    var e = entry.Effect;
                    writer.Write(e.Draw); writer.Write(e.Light); writer.Write(e.Stagger); writer.Write(e.Discard);
                    writer.Write(e.Utility); writer.Write(e.CostAfter ?? -1); writer.Write(e.DiceValueDelta);
                    writer.Write(e.Face != null);
                    if (e.Face != null) { writer.Write(e.Face.packageId ?? ""); writer.Write(e.Face.id); }
                    WritePages(writer, e.GainedPages);
                    WritePages(writer, e.LostPages);
                }
                return bytes.ToArray();
            }
        }

        private static bool SameInput(string a, string b)
        {
            // The last component is synthetic selection/hover state.
            int endA = a.LastIndexOf('/'), endB = b.LastIndexOf('/');
            return endA >= 0 && endA == endB && string.CompareOrdinal(a, 0, b, 0, endA) == 0;
        }

        private static bool SameWidgetState(string a, string b) =>
            a.EndsWith("/selected", StringComparison.Ordinal) == b.EndsWith("/selected", StringComparison.Ordinal);

        private static void RecordSecond(List<TrialRow> entries, Trial first, string second, Observation before,
            Observation middle, Observation after)
        {
            if (middle.Difference(after) == null) return;
            var total = before.Difference(after);
            if (total != null) entries.Add(new TrialRow { Unit = first.Unit, Slot = first.Slot,
                Key = first.Key + NextGesture + second, Effect = total });
        }

        internal static List<TrialRow> Decode(byte[] bytes)
        {
            var entries = new List<TrialRow>();
            using (var reader = new BinaryReader(new MemoryStream(bytes, false)))
            {
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    var entry = new TrialRow { Unit = reader.ReadInt32(), Slot = reader.ReadInt32(), Key = reader.ReadString() };
                    var effect = new HandActionEffect { Draw = reader.ReadInt32(), Light = reader.ReadInt32(),
                        Stagger = reader.ReadInt32(), Discard = reader.ReadBoolean(), Utility = reader.ReadSingle() };
                    int cost = reader.ReadInt32();
                    if (cost >= 0) effect.CostAfter = cost;
                    effect.DiceValueDelta = reader.ReadSingle();
                    if (reader.ReadBoolean()) effect.Face = new LorId(reader.ReadString(), reader.ReadInt32());
                    effect.GainedPages = ReadPages(reader);
                    effect.LostPages = ReadPages(reader);
                    entry.Effect = effect;
                    entries.Add(entry);
                }
            }
            return entries;
        }

        private static void WritePages(BinaryWriter writer, LorId[] pages)
        {
            writer.Write(pages == null ? -1 : pages.Length);
            if (pages == null) return;
            foreach (var page in pages) { writer.Write(page.packageId ?? ""); writer.Write(page.id); }
        }

        private static LorId[] ReadPages(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count == -1) return null;
            if (count < 0 || count > 32768) throw new InvalidDataException("Invalid number of observed pages");
            var pages = new LorId[count];
            for (int i = 0; i < count; i++) pages[i] = new LorId(reader.ReadString(), reader.ReadInt32());
            return pages;
        }

        // Compare observable battle outcomes in the guest's perspective. Unknown code runs
        // in the child player before these values are read, including its ordinary mod callbacks.
        private sealed class Observation
        {
            private readonly float board, dice;
            private readonly int light, stagger, cost;
            private readonly LorId face;
            private readonly List<BattleDiceCardModel> hand;
            private readonly LorId[] handIds;
            private readonly BattleDiceCardModel physical;
            internal Observation(BattleUnitModel owner, BattleDiceCardModel card, List<BattleUnitModel> units)
            {
                physical = card;
                hand = owner.allyCardDetail.GetHand();
                handIds = hand.Select(c => c.GetID()).ToArray();
                light = owner.PlayPoint - owner.cardSlotDetail.ReservedPlayPoint;
                stagger = owner.breakDetail.breakGauge;
                cost = card.GetCost();
                face = card.GetID();
                dice = card.GetBehaviourList().Sum(b => (b.Min + b.Dice) * .5f);
                foreach (var u in units)
                {
                    float power = u.hp + (u.IsDead() ? -24 : 0);
                    if (u != owner) power += u.breakDetail.breakGauge * .65f + u.PlayPoint * 2f;
                    foreach (var buf in u.bufListDetail.GetActivatedBufList().Concat(u.bufListDetail.GetReadyBufList()))
                        if (!buf.IsDestroyed())
                            power += (buf.positiveType == BufPositiveType.Positive ? 1 : buf.positiveType == BufPositiveType.Negative ? -1 : 0) * buf.stack * 1.5f;
                    board += u.faction == owner.faction ? power : -power;
                }
            }

            internal HandActionEffect Difference(Observation after)
            {
                bool discarded = hand.Contains(physical) && !after.hand.Contains(physical);
                var lost = new List<LorId>();
                var gained = new List<LorId>();
                for (int i = 0; i < hand.Count; i++)
                {
                    if (hand[i] == physical) continue;
                    int next = after.hand.IndexOf(hand[i]);
                    if (next < 0 || handIds[i] != after.handIds[next]) lost.Add(handIds[i]);
                }
                for (int i = 0; i < after.hand.Count; i++)
                {
                    int old = hand.IndexOf(after.hand[i]);
                    if (old < 0 || after.hand[i] != physical && after.handIds[i] != handIds[old]) gained.Add(after.handIds[i]);
                }
                var effect = new HandActionEffect {
                    Light = after.light - light, Stagger = after.stagger - stagger, Discard = discarded,
                    Draw = gained.Count, GainedPages = gained.ToArray(), LostPages = lost.ToArray(), Utility = after.board - board,
                    Face = face != after.face ? after.face : null, CostAfter = cost != after.cost ? (int?)after.cost : null,
                    // When the face changed, the planner reads the new face's printed dice directly.
                    DiceValueDelta = face == after.face ? after.dice - dice : 0
                };
                return effect.Light != 0 || effect.Stagger != 0 || discarded || effect.Draw != 0 || lost.Count != 0 || effect.Face != null ||
                    effect.CostAfter.HasValue || effect.DiceValueDelta != 0 || effect.Utility != 0 ? effect : null;
            }
        }
    }
}
