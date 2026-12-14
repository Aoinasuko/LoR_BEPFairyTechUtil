using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using LOR_DiceSystem;
using Steamworks;
using UnityEngine;
using Card = BattleDiceCardModel;
using Unit = BattleUnitModel;
using Play = BattlePlayingCardDataInUnitModel;
using Target = BattlePlayingCardDataInUnitModel.SubTarget;

namespace BEPFTU.RuinaDuelPatch
{
    // Send Tab actions and selected secondary dice on the same ordered stream
    // as placements, without spending a die.
    internal static class Extended
    {
        internal const byte Message = 0x6B;
        private const int MaxPayload = 4096;
        private const string Session = "RuinaDuel.Battle.DuelSession";
        private const string Turn = "RuinaDuel.Battle.TurnSync";
        private const string Transport = "RuinaDuel.Net.P2PTransport";
        private const string Choice = "BEPKeywordSet.Choice_Page";
        private const string Burn = "BEPKeywordSet.Incineration_Runtime";
        private const string Group = "BEPKeywordSet.GroupCombat_Targets";
        private const string Hands = "BEPKeywordSet.ExtendedHand_Runtime";
        private const string Selection = "BEPFTU.SubTargetSelect.Selection";
        internal enum Input : byte { Flip, Incinerate, Switch, Area }

        private static FieldInfo active, battle, testing, round, localCommit, peerCommit;
        private static Func<byte, byte[], bool> send, park;
        private static Func<bool> canAct, busy;
        private static Func<Card, bool> flip;
        private static Func<Unit, Card, bool> discard, canBurnExtra;
        private static Func<List<Card>, Unit, List<Card>> combined;
        private static Func<Play, List<Target>> targets;
        private static Func<Play, List<List<Target>>> options;
        private static Func<IReadOnlyList<Target>> picks;
        private static Func<Unit, int, bool> canSelect;
        private static readonly ConditionalWeakTable<Play, byte[]> pending = new ConditionalWeakTable<Play, byte[]>();
        private static Unit remoteOwner;
        private static Card remoteCard;

        private static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(Extended), name);

        internal static void Install(Harmony harmony)
        {
            ExtendedDice.Install(harmony);
            if (Bridge.Type(Hands) != null)
            {
                combined = Bridge.Bind<Func<List<Card>, Unit, List<Card>>>(Hands, "CardsForEvents");
                canBurnExtra = Bridge.Bind<Func<Unit, Card, bool>>(Hands, "CanIncinerate");
                harmony.Patch(Bridge.Method(Turn, "LocateCard"), transpiler: Patch(nameof(IncludeExtraHands)));
                harmony.Patch(Bridge.Method(Turn, "FindCardFor"), transpiler: Patch(nameof(IncludeExtraHands)));
            }
            bool keywords = Bridge.Type(Choice) != null;
            bool selection = Bridge.Type(Selection) != null;
            if (!keywords && !selection) return;

            var session = Bridge.Type(Session);
            active = AccessTools.Field(session, "IsActive");
            battle = AccessTools.Field(session, "InBattle");
            round = AccessTools.Field(session, "RoundIndex");
            localCommit = AccessTools.Field(session, "LocalCommitted");
            peerCommit = AccessTools.Field(session, "PeerCommitted");
            testing = AccessTools.Field(Bridge.Type("RuinaDuel.TestMode"), "Enabled");
            send = Bridge.Bind<Func<byte, byte[], bool>>(Transport, "SendGame");
            park = Bridge.Bind<Func<byte, byte[], bool>>(Turn, "ParkIfRoundNotReady");
            var handlers = (Dictionary<byte, Action<SteamId, byte[]>>)AccessTools.Field(
                Bridge.Type(Transport), "GameHandlers").GetValue(null);
            if (handlers.ContainsKey(Message)) throw new InvalidOperationException("RuinaDuel message 0x6B already registered.");

            if (keywords) InstallKeywords(harmony);
            if (selection)
            {
                picks = Bridge.Bind<Func<IReadOnlyList<Target>>>(Selection, "get_Picks");
                canSelect = Bridge.Bind<Func<Unit, int, bool>>(Selection, "CanSelect");
                harmony.Patch(Bridge.Method(Selection, "Apply"), postfix: Patch(nameof(AfterSelection)));
                harmony.Patch(Bridge.Method(Turn, "SendPlacement"), postfix: Patch(nameof(AfterPlacement)));
            }
            handlers.Add(Message, Receive);
        }

        private static void InstallKeywords(Harmony harmony)
        {
            canAct = Bridge.Bind<Func<bool>>(Turn, "CanActNow");
            busy = Bridge.Bind<Func<bool>>(Burn, "get_IsBusy");
            targets = Bridge.Bind<Func<Play, List<Target>>>(Group, "GetTargets");
            options = Bridge.Bind<Func<Play, List<List<Target>>>>(Group, "GetOptions");
            harmony.Patch(Bridge.Method(Choice, "TryFlip"), Patch(nameof(BeforeFlip)), Patch(nameof(AfterAction)));
            harmony.Patch(Bridge.Method(Burn, "TryStart"), Patch(nameof(AllowBurn)));
            harmony.Patch(Bridge.Method(Burn, "TryResolve"), Patch(nameof(BeforeBurn)), Patch(nameof(AfterAction)));
            harmony.Patch(Bridge.Method(Burn, "InHand"), postfix: Patch(nameof(AllowMirroredBurn)));
            harmony.Patch(Bridge.Method(Group, "TrySwitch"), Patch(nameof(AllowSwitch)));
            harmony.Patch(Bridge.Method(Group, "Update"), postfix: Patch(nameof(AfterSwitch)));
            // A burn is animated locally. Do not let the duel commit before Util
            // has charged the cost and dispatched the corresponding discard.
            harmony.Patch(Bridge.Method("RuinaDuel.Battle.RoundCommitGate", "Prefix"), Patch(nameof(AllowCommit)));
            flip = Bridge.Bind<Func<Card, bool>>(Choice, "TryFlip");
            discard = Bridge.Bind<Func<Unit, Card, bool>>(Burn, "TryDiscard");
        }

        private static bool Online => (bool)active.GetValue(null) && (bool)battle.GetValue(null) &&
            !(bool)testing.GetValue(null);

        private static bool AllowCommit() => !Online || !busy();
        private static bool AllowBurn() => !Online || canAct();
        // A placement can immediately pass the turn. Its secondary targets
        // remain selectable until the owning player commits.
        private static bool AllowSwitch() => !Online || !(bool)localCommit.GetValue(null);

        private static List<Card> Hand(Unit owner)
        {
            var hand = owner.allyCardDetail.GetHand();
            return combined == null ? hand : combined(hand, owner);
        }

        // Both ends need the same index for a physical copy. Appending the other
        // playable hands preserves every existing normal-hand index.
        private static IEnumerable<CodeInstruction> IncludeExtraHands(IEnumerable<CodeInstruction> instructions)
        {
            var get = AccessTools.Method(typeof(BattleAllyCardDetail), "GetHand");
            var add = Bridge.Method(Hands, "CardsForEvents");
            bool found = false;
            foreach (var instruction in instructions)
            {
                yield return instruction;
                if (!instruction.Calls(get)) continue;
                found = true;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, add);
            }
            if (!found) throw new InvalidOperationException("Unsupported RuinaDuel hand lookup.");
        }

        private static bool BeforeFlip(Card card, out byte[] __state)
        {
            __state = null;
            if (!Online || remoteCard != null) return true;
            if (card == null || !canAct()) return false;
            // Some native draw paths leave owner unset until the page is used.
            foreach (var unit in BattleObjectManager.instance.GetList())
                if (unit.faction == Faction.Player && unit.allyCardDetail != null &&
                    Capture(Input.Flip, unit, card, out __state)) return true;
            return false;
        }

        private static bool BeforeBurn(Unit owner, Card card, out byte[] __state)
        {
            __state = null;
            return !Online || remoteCard != null ||
                (canAct() && owner.faction == Faction.Player && Capture(Input.Incinerate, owner, card, out __state));
        }

        private static bool Capture(Input kind, Unit owner, Card card, out byte[] data)
        {
            int index = Hand(owner).IndexOf(card);
            data = index < 0 ? null : Encode(kind, owner, index, card.GetID(), null);
            return data != null;
        }

        private static void AfterAction(bool __result, byte[] __state)
        {
            if (__result && __state != null) Ship(__state);
        }

        // Only relax Util's player-faction test for the exact mirrored copy.
        // TryDiscard still checks the phase, keyword, current Light and reservations.
        private static void AllowMirroredBurn(Unit owner, Card card, ref bool __result)
        {
            if (remoteCard == null || card != remoteCard || owner != remoteOwner) return;
            __result = owner.allyCardDetail.GetHand().Contains(card) ||
                (canBurnExtra != null && canBurnExtra(owner, card));
        }

        private static void AfterSwitch(Play action, bool advance)
        {
            if (!advance || !Online || action.owner.faction != Faction.Player) return;
            var chosen = targets(action);
            if (chosen.Count != 0)
                Ship(Encode(Input.Switch, action.owner, action.slotOrder, action.card.GetID(), chosen));
        }

        private static bool IsArea(Play action)
        {
            var range = action.card.GetSpec().Ranged;
            return range == CardRange.FarArea || range == CardRange.FarAreaEach;
        }

        // Apply runs inside the click handler, before RuinaDuel ships the placement.
        // Keep the payload on that exact assignment until the placement succeeds.
        internal static void AfterSelection(Play action, bool __result)
        {
            if (!__result || !Online || action.owner.faction != Faction.Player) return;
            bool area = IsArea(action);
            var chosen = area ? picks() : targets?.Invoke(action);
            if (chosen != null && chosen.Count > 0)
                pending.Add(action, Encode(area ? Input.Area : Input.Switch, action.owner, action.slotOrder,
                    action.card.GetID(), chosen));
        }

        internal static void AfterPlacement(bool __result, Faction srcFaction, int srcIndex, int srcOrder,
            DiceCardXmlInfo cardDefinition)
        {
            if (!Online || srcFaction != Faction.Player || srcOrder < 0) return;
            var slots = BattleObjectManager.instance.GetUnitWithIndex(srcFaction, srcIndex)?.cardSlotDetail?.cardAry;
            var action = slots != null && srcOrder < slots.Count ? slots[srcOrder] : null;
            if (action == null || action.card?.XmlData != cardDefinition || !pending.TryGetValue(action, out var data)) return;
            pending.Remove(action);
            if (__result) Ship(data);
        }

        internal static byte[] Encode(Input kind, Unit owner, int slot, LorId id, IReadOnlyList<Target> chosen)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                w.Write((int)round.GetValue(null)); // header required by TurnSync's parking queue
                w.Write((byte)kind);
                w.Write(owner.index);
                w.Write(slot);
                w.Write(id.id);
                var package = Encoding.UTF8.GetBytes(id.packageId ?? "");
                if (19L + package.Length + (kind == Input.Area ? 9L : 8L) * (chosen?.Count ?? 0) > MaxPayload)
                    throw new InvalidDataException("Oversized keyword action.");
                w.Write((ushort)package.Length);
                w.Write(package);
                if (chosen != null)
                    foreach (var target in chosen)
                    {
                        // Some mass attacks also hit allies. Both factions reuse unit indices.
                        if (kind == Input.Area) w.Write(target.target.faction == owner.faction);
                        w.Write(target.target.index);
                        w.Write(target.targetSlotOrder);
                    }
                return stream.ToArray();
            }
        }

        private static void Ship(byte[] data)
        {
            if (!send(Message, data))
                Debug.LogError(Entry.Tag + "Could not send keyword action.");
        }

        private static void Receive(SteamId from, byte[] data)
        {
            if (data == null || data.Length < 19 || data.Length > MaxPayload ||
                !(bool)active.GetValue(null) || (bool)testing.GetValue(null) || park(Message, data)) return;
            if ((bool)peerCommit.GetValue(null)) throw new InvalidDataException("Keyword action after commit.");
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                r.ReadInt32();
                var kind = (Input)r.ReadByte();
                var owner = BattleObjectManager.instance.GetUnitWithIndex(Faction.Enemy, r.ReadInt32());
                int slot = r.ReadInt32();
                int number = r.ReadInt32();
                int size = r.ReadUInt16();
                if (size > data.Length - r.BaseStream.Position || owner == null || owner.IsDead() || slot < 0)
                    throw new InvalidDataException("Invalid peer keyword source.");
                var id = new LorId(Encoding.UTF8.GetString(r.ReadBytes(size)), number);
                if ((kind == Input.Switch && targets != null) || (kind == Input.Area && canSelect != null))
                {
                    ApplyTargets(kind, owner, slot, id, r);
                    SingletonBehavior<BattleManagerUI>.Instance?.ui_TargetArrow?.UpdateTargetList();
                    return;
                }
                if (flip == null || (kind != Input.Flip && kind != Input.Incinerate) || r.BaseStream.Position != data.Length ||
                    (!(bool)localCommit.GetValue(null) && canAct()))
                    throw new InvalidDataException("Invalid peer keyword action or turn.");
                var hand = Hand(owner);
                if (slot >= hand.Count || hand[slot]?.GetID() != id)
                    throw new InvalidDataException("Peer keyword hand mismatch for " + id);
                remoteOwner = owner;
                remoteCard = hand[slot];
                try
                {
                    if (!(kind == Input.Flip ? flip(remoteCard) : discard(owner, remoteCard)))
                        throw new InvalidDataException("Peer keyword action rejected for " + id);
                }
                finally { remoteCard = null; remoteOwner = null; }
            }
        }

        internal static void ApplyTargets(Input kind, Unit owner, int slot, LorId id, BinaryReader r)
        {
            var slots = owner.cardSlotDetail?.cardAry;
            var action = slots != null && slot < slots.Count ? slots[slot] : null;
            if (action?.card == null || action.card.GetID() != id || action.owner != owner)
                throw new InvalidDataException("Peer secondary target card mismatch.");
            if (kind == Input.Area)
            {
                ApplyArea(action, r);
                return;
            }
            var current = targets(action);
            if (current.Count == 0 || r.BaseStream.Length - r.BaseStream.Position != 8 * current.Count)
                throw new InvalidDataException("Invalid group-combat target count.");
            // Accept only targets offered by Util and at most one die per unit.
            var legal = options(action);
            var chosen = new List<Target>();
            for (int i = 0; i < current.Count; i++)
            {
                int index = r.ReadInt32(), die = r.ReadInt32();
                var unit = legal.Find(row => row[0].target.index == index);
                var target = unit?.Find(item => item.targetSlotOrder == die);
                if (target == null) throw new InvalidDataException("Invalid group-combat target.");
                legal.Remove(unit);
                chosen.Add(target);
            }
            current.Clear();
            current.AddRange(chosen);
        }

        private static void ApplyArea(Play action, BinaryReader r)
        {
            long bytes = r.BaseStream.Length - r.BaseStream.Position;
            if (!IsArea(action) || bytes == 0 || bytes % 9 != 0 || bytes / 9 > action.subTargets.Count)
                throw new InvalidDataException("Invalid mass attack or target count.");
            // Validate the whole selection before changing any of the native dice.
            var chosen = new Dictionary<Target, int>();
            while (r.BaseStream.Position < r.BaseStream.Length)
            {
                bool ally = r.ReadBoolean();
                int index = r.ReadInt32(), die = r.ReadInt32();
                var sub = action.subTargets.Find(s => s.target.index == index &&
                    (s.target.faction == action.owner.faction) == ally);
                if (sub == null || chosen.ContainsKey(sub) || !canSelect(sub.target, die))
                    throw new InvalidDataException("Invalid mass attack target.");
                chosen.Add(sub, die);
            }
            foreach (var pair in chosen) pair.Key.targetSlotOrder = pair.Value;
        }
    }
}
