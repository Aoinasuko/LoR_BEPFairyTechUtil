using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPFTU.RuinaDuelPatch
{
    // ExtraDice stores its marks in weak tables keyed by the physical XML die.
    // RuinaDuel's field serializer creates new dice, bypassing DiceBehaviour.Copy.
    internal static class ExtendedDice
    {
        private const string Masters = "RuinaDuel.Battle.MasterDefinitions";
        private const string Rng = "RuinaDuel.Battle.RngSync";
        private const string Coin = "BEPKeywordSet.Coin_Die";
        private const string Dice = "BEPKeywordSet.DiceUtilities";
        private const int Header = 0x01504542; // BEP, version 1

        [Flags]
        private enum Mark : byte
        {
            Retained = 1, Linked = 2, Guaranteed = 4, Subtractive = 8,
            Coin = 16, Resonance = 32, External = 64, Void = 128
        }

        private delegate bool TryPower(DiceBehaviour die, out int power);
        private static TryPower tryPower;
        private static Func<DiceBehaviour, bool> resonance;
        private static Action<DiceBehaviour, int, bool> setCoin;
        private static Func<string, string> hash;
        private static Func<bool> syncedNow;
        private static Func<BattleUnitModel> contextUnit;
        private static Action<BattleUnitModel> pushUnit;
        private static Action popUnit;
        private static ConditionalWeakTable<DiceBehaviour, object> external;
        private static Action<DiceBehaviour> markExternal;
        private static readonly Mark[] Kinds = { Mark.Retained, Mark.Linked, Mark.Guaranteed, Mark.Subtractive, Mark.Void };
        private static readonly Func<DiceBehaviour, bool>[] checks = new Func<DiceBehaviour, bool>[Kinds.Length];
        private static readonly Action<DiceBehaviour>[] setters = new Action<DiceBehaviour>[Kinds.Length];

        internal static void Bind()
        {
            for (int i = 0; i < Kinds.Length; i++)
            {
                string type = "BEPKeywordSet." + Kinds[i] + "_Die";
                if (Kinds[i] == Mark.Void && Bridge.Type(type) == null)
                {
                    // An older ExtraDice can still exchange its existing die types.
                    checks[i] = _ => false;
                    setters[i] = _ => throw new InvalidDataException("Void dice require updated ExtraDice.");
                    continue;
                }
                checks[i] = Bridge.Bind<Func<DiceBehaviour, bool>>(type, "Is" + Kinds[i]);
                setters[i] = Bridge.Bind<Action<DiceBehaviour>>(type, "Mark");
            }
            tryPower = Bridge.Bind<TryPower>(Coin, "TryGet");
            resonance = Bridge.Bind<Func<DiceBehaviour, bool>>(Coin, "IsResonance");
            setCoin = Bridge.Bind<Action<DiceBehaviour, int, bool>>(Coin, "SetDefinition");
            markExternal = Bridge.Bind<Action<DiceBehaviour>>(Dice, "MarkNonStandardDie");
            external = (ConditionalWeakTable<DiceBehaviour, object>)AccessTools.Field(
                Bridge.Type(Dice), "ExternalDieTypes").GetValue(null);
            hash = Bridge.Bind<Func<string, string>>(Masters, "Hash");
            syncedNow = Bridge.Bind<Func<bool>>(Rng, "get_SyncedNow");
            contextUnit = Bridge.Bind<Func<BattleUnitModel>>(Rng, "get_CurrentContextUnit");
            pushUnit = Bridge.Bind<Action<BattleUnitModel>>(Rng, "PushUnitContext");
            popUnit = Bridge.Bind<Action>(Rng, "PopUnitContext");
        }

        internal static void Install(Harmony harmony)
        {
            if (Bridge.Type(Coin) == null) return;
            Bind();
            harmony.Patch(Bridge.Method(Masters, "WriteValue"),
                postfix: new HarmonyMethod(typeof(ExtendedDice), nameof(WriteTrailer)));
            harmony.Patch(Bridge.Method(Masters, "ReadValue"),
                postfix: new HarmonyMethod(typeof(ExtendedDice), nameof(ReadTrailer)));
            harmony.Patch(Bridge.Method(Masters, "CardSignature"),
                postfix: new HarmonyMethod(typeof(ExtendedDice), nameof(Sign)));
            harmony.Patch(Bridge.Method("BEPKeywordSet.Coin_Runtime+Patch_Roll", "Prefix"),
                prefix: new HarmonyMethod(typeof(ExtendedDice), nameof(EnterCoin)),
                transpiler: new HarmonyMethod(typeof(ExtendedDice), nameof(SyncCoin)),
                finalizer: new HarmonyMethod(typeof(ExtendedDice), nameof(ExitCoin)));
        }

        // When Util loads first, a coin replaces RollDice before the duel's own
        // prefix gets to select the host/guest stream. Scope that case explicitly.
        internal static void EnterCoin(BattleDiceBehavior __0, out bool __state)
        {
            __state = false;
            var owner = __0?.card?.owner;
            if (owner == null || !syncedNow() || contextUnit() == owner ||
                !tryPower(__0.behaviourInCard, out _)) return;
            pushUnit(owner);
            __state = true;
        }

        internal static void ExitCoin(bool __state)
        {
            if (__state) popUnit();
        }

        // The shim falls back to RandomUtil outside the duel.
        internal static IEnumerable<CodeInstruction> SyncCoin(IEnumerable<CodeInstruction> instructions)
        {
            var range = AccessTools.Method(typeof(RandomUtil), "Range", new[] { typeof(int), typeof(int) });
            var synced = Bridge.Method("RuinaDuel.Battle.RngShims", "RandomRangeInclusive");
            bool found = false;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(range)) instruction.operand = synced;
                if (instruction.Calls(synced)) found = true;
                yield return instruction;
            }
            if (!found) throw new InvalidOperationException("Unsupported ExtraDice coin roll.");
        }

        // Root cards are the only objects with this trailer. Keeping the original
        // base64 envelope also covers RuinaDuel's binary StateHash definition table.
        internal static void WriteTrailer(BinaryWriter w, object value, int depth)
        {
            if (depth != 0 || !(value is DiceCardXmlInfo page)) return;
            var marks = Encode(page);
            if (marks != null) w.Write(marks);
        }

        internal static void Sign(DiceCardXmlInfo x, ref string __result)
        {
            var marks = Encode(x);
            if (marks != null) __result = hash(__result + ":" + Convert.ToBase64String(marks));
        }

        private static byte[] Encode(DiceCardXmlInfo page)
        {
            var dice = page?.DiceBehaviourList;
            if (dice == null) return null;
            // Leave ordinary cards byte-for-byte unchanged. Allocate only on the
            // first marked die, filling unmarked positions with zeroes.
            MemoryStream stream = null;
            BinaryWriter writer = null;
            for (int i = 0; i < dice.Count; i++)
            {
                var die = dice[i];
                Mark flags = 0;
                int power = 0;
                if (die != null)
                {
                    for (int k = 0; k < Kinds.Length; k++)
                        if (checks[k](die)) flags |= Kinds[k];
                    if (external.TryGetValue(die, out _)) flags |= Mark.External;
                    if (tryPower(die, out power))
                        flags |= Mark.Coin | (resonance(die) ? Mark.Resonance : 0);
                    // Void supersedes any previous marks, including external ones.
                    if ((flags & Mark.Void) != 0) flags = Mark.Void;
                }
                if (writer == null)
                {
                    if (flags == 0) continue;
                    stream = new MemoryStream();
                    writer = new BinaryWriter(stream);
                    writer.Write(Header);
                    writer.Write(checked((ushort)dice.Count));
                    stream.Position += i;
                }
                writer.Write((byte)flags);
                if ((flags & Mark.Coin) != 0) writer.Write(power);
            }
            return stream?.ToArray();
        }

        internal static void ReadTrailer(BinaryReader r, int depth, object __result)
        {
            if (depth != 0 || !(__result is DiceCardXmlInfo page) ||
                r.BaseStream.Position == r.BaseStream.Length) return;
            var dice = page.DiceBehaviourList;
            if (r.ReadInt32() != Header || dice == null || r.ReadUInt16() != dice.Count)
                throw new InvalidDataException("Invalid ExtraDice definition header.");
            foreach (var die in dice)
            {
                var flags = (Mark)r.ReadByte();
                if (flags == 0) continue;
                if (die == null || ((flags & Mark.Void) != 0 && flags != Mark.Void) ||
                    (flags & (Mark.Coin | Mark.Resonance)) == Mark.Resonance ||
                    ((flags & Mark.Subtractive) != 0 && die.Type != BehaviourType.Atk))
                    throw new InvalidDataException("Invalid ExtraDice marks.");
                for (int k = 0; k < Kinds.Length; k++)
                    if ((flags & Kinds[k]) != 0) setters[k](die);
                if ((flags & Mark.External) != 0) markExternal(die);
                if ((flags & Mark.Coin) != 0) setCoin(die, r.ReadInt32(), (flags & Mark.Resonance) != 0);
            }
            if (r.BaseStream.Position != r.BaseStream.Length)
                throw new InvalidDataException("Trailing ExtraDice definition data.");
        }
    }
}
