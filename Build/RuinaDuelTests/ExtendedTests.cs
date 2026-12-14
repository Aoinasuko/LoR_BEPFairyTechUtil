using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using HarmonyLib;
using LOR_DiceSystem;
using Steamworks;
using Play = BattlePlayingCardDataInUnitModel;
using Target = BattlePlayingCardDataInUnitModel.SubTarget;

namespace BEPFTU.RuinaDuelPatch
{
    internal static class ExtendedTests
    {
        private static DiceCardXmlInfo Page() => new DiceCardXmlInfo
        {
            _id = 81,
            DiceBehaviourList = { new DiceBehaviour(), new DiceBehaviour { Type = BehaviourType.Atk },
                                  new DiceBehaviour(), new DiceBehaviour() }
        };

        private static byte[] Write(DiceCardXmlInfo page)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                ExtendedDice.WriteTrailer(writer, page, 0);
                return stream.ToArray();
            }
        }

        private static DiceCardXmlInfo Read(byte[] data)
        {
            var page = Page();
            using (var reader = new BinaryReader(new MemoryStream(data)))
                ExtendedDice.ReadTrailer(reader, 0, page);
            return page;
        }

        private static string Signature(DiceCardXmlInfo page)
        {
            string result = "plain";
            ExtendedDice.Sign(page, ref result);
            return result;
        }

        private static void Reject(byte[] data)
        {
            try { Read(data); }
            catch (InvalidDataException) { return; }
            catch (EndOfStreamException) { return; }
            throw new Exception("Accepted malformed ExtraDice data.");
        }

        private static void CheckVoid()
        {
            const string type = "BEPKeywordSet.Void_Die";
            var page = Page();
            Bridge.Bind<Action<DiceBehaviour>>(type, "Mark")(page.DiceBehaviourList[1]);
            Bridge.Bind<Action<DiceBehaviour>>("BEPKeywordSet.DiceUtilities", "MarkNonStandardDie")(page.DiceBehaviourList[1]);
            var data = Write(page);
            var copy = Read(data);
            if (data.Length != 10 || data[7] != 128 ||
                !Bridge.Bind<Func<DiceBehaviour, bool>>(type, "IsVoid")(copy.DiceBehaviourList[1]) ||
                !Write(copy).SequenceEqual(data) || Signature(copy) == "plain" || Signature(copy) != Signature(page))
                throw new Exception("Void die did not round-trip as a standalone mark.");
            for (int bit = 1; bit < 128; bit <<= 1)
            {
                data[7] = (byte)(128 | bit);
                // Supply a zero Coin power so a missing payload cannot cause the rejection.
                Reject(bit == 16 ? data.Concat(new byte[4]).ToArray() : data);
            }
        }

        private static bool OfflineHost(BattleUnitModel u, ref bool __result)
        {
            __result = u.faction == Faction.Enemy;
            return false;
        }

        private static void CheckCoin(BattleUnitModel unit)
        {
            const string rng = "RuinaDuel.Battle.RngSync";
            var current = Bridge.Bind<Func<BattleUnitModel>>(rng, "get_CurrentContextUnit");
            var enabled = AccessTools.Field(Bridge.Type("RuinaDuel.TestMode"), "Enabled");
            var die = new BattleDiceBehavior
            {
                behaviourInCard = new DiceBehaviour(),
                card = new BattlePlayingCardDataInUnitModel { owner = unit }
            };
            Bridge.Bind<Action<DiceBehaviour, int, bool>>("BEPKeywordSet.Coin_Die", "SetDefinition")
                (die.behaviourInCard, -11, true);
            // SteamLobby.IsHost needs Unity's native frame clock, even on a CLR test runner.
            var offline = new Harmony("BEPFTU.RuinaDuelPatch.Tests");
            offline.Patch(Bridge.Method("RuinaDuel.Battle.TurnSync", "IsHostSideUnit"),
                prefix: new HarmonyMethod(typeof(ExtendedTests), nameof(OfflineHost)));
            try
            {
                enabled.SetValue(null, true);
                Bridge.Bind<Action<int>>(rng, "Begin")(431);
                ExtendedDice.EnterCoin(die, out bool entered);
                if (!entered || current() != unit) throw new Exception("Coin roll has no unit context.");
                ExtendedDice.EnterCoin(die, out bool nested);
                if (nested) throw new Exception("Duplicate RNG scope.");
                Bridge.Bind<Func<int, int, int>>("RuinaDuel.Battle.RngShims", "RandomRangeInclusive")(1, 100);
                ExtendedDice.ExitCoin(entered);
                int Count(string name) => (int)AccessTools.Field(Bridge.Type(rng), name).GetValue(null);
                if (current() != null || Count("CountMain") != 0 || Count("CountHost") + Count("CountGuest") != 1)
                    throw new Exception("Coin RNG stream mismatch.");
            }
            finally
            {
                Bridge.Bind<Action>(rng, "End")();
                enabled.SetValue(null, false);
                offline.UnpatchSelf();
            }
        }

        // Exercise the real RuinaDuel dispatcher and parking queue.
        internal static void CheckDelivery()
        {
            const string transport = "RuinaDuel.Net.P2PTransport";
            if (Bridge.Bind<Func<byte, bool>>(transport, "IsSupersedeType")(Extended.Message))
                throw new Exception("Keyword actions need ordered delivery.");
            var dispatch = Bridge.Bind<Action<SteamId, byte, byte[]>>(transport, "Dispatch");
            var pump = Bridge.Bind<Action>("RuinaDuel.Battle.TurnSync", "PumpPending");
            var inHand = Bridge.Bind<Func<BattleUnitModel, BattleDiceCardModel, bool>>(
                "BEPKeywordSet.Incineration_Runtime", "InHand");
            var session = Bridge.Type("RuinaDuel.Battle.DuelSession");
            var active = AccessTools.Field(session, "IsActive");
            var battle = AccessTools.Field(session, "InBattle");
            var round = AccessTools.Field(session, "RoundIndex");
            var flip = AccessTools.Field(typeof(Extended), "flip");
            var discard = AccessTools.Field(typeof(Extended), "discard");
            var realFlip = flip.GetValue(null);
            var realDiscard = discard.GetValue(null);
            var stage = AccessTools.Field(typeof(Singleton<StageController>), "_instance");
            var saved = stage.GetValue(null);
            var logging = UnityEngine.Debug.unityLogger.logEnabled;
            var owner = (BattleUnitModel)FormatterServices.GetUninitializedObject(typeof(BattleUnitModel));
            owner.index = 3;
            owner.faction = Faction.Enemy;
            owner.allyCardDetail = new BattleAllyCardDetail(owner);
            var hand = new List<BattleDiceCardModel>();
            var xml = new DiceCardXmlInfo { workshopID = "bep.pageappend.temporary", _id = 1500000042 };
            for (int i = 0; i < 2; i++)
            {
                var card = (BattleDiceCardModel)FormatterServices.GetUninitializedObject(typeof(BattleDiceCardModel));
                AccessTools.Field(typeof(BattleDiceCardModel), "_xmlData").SetValue(card, xml);
                hand.Add(card);
            }
            AccessTools.Field(typeof(BattleAllyCardDetail), "_cardInHand").SetValue(owner.allyCardDetail, hand);
            try
            {
                UnityEngine.Debug.unityLogger.logEnabled = false;
                var fake = (StageController)FormatterServices.GetUninitializedObject(typeof(StageController));
                AccessTools.Field(typeof(StageController), "_phase").SetValue(fake, StageController.StagePhase.ApplyLibrarianCardPhase);
                stage.SetValue(null, fake);
                BattleObjectManager.instance.GetList().Add(owner);
                active.SetValue(null, true);
                battle.SetValue(null, true);
                round.SetValue(null, 5);
                string seen = "";
                flip.SetValue(null, (Func<BattleDiceCardModel, bool>)(card =>
                {
                    seen += "flip" + hand.IndexOf(card);
                    return true;
                }));
                discard.SetValue(null, (Func<BattleUnitModel, BattleDiceCardModel, bool>)((unit, card) =>
                {
                    if (inHand(unit, card)) seen += "burn" + hand.IndexOf(card);
                    return true;
                }));
                var first = Extended.Encode(Extended.Input.Flip, owner, 1, xml.id, null);
                var second = Extended.Encode(Extended.Input.Incinerate, owner, 0, xml.id, null);
                round.SetValue(null, 4);
                dispatch(default, Extended.Message, first);
                dispatch(default, Extended.Message, second);
                pump();
                if (seen != "") throw new Exception("A future-round action ran early.");
                round.SetValue(null, 5);
                pump();
                pump();
                if (seen != "flip1burn0" || inHand(owner, hand[0]))
                    throw new Exception("Invalid mirrored hand or replay: " + seen);
                CheckSelectedTargets(owner, hand[0]);
                CheckCoin(owner);
            }
            finally
            {
                flip.SetValue(null, realFlip);
                discard.SetValue(null, realDiscard);
                BattleObjectManager.instance.GetList().Remove(owner);
                active.SetValue(null, false);
                battle.SetValue(null, false);
                round.SetValue(null, 0);
                stage.SetValue(null, saved);
                UnityEngine.Debug.unityLogger.logEnabled = logging;
            }
        }

        private static void CheckSelectedTargets(BattleUnitModel peer, BattleDiceCardModel card)
        {
            BattleUnitModel Unit(Faction side, int index)
            {
                var unit = (BattleUnitModel)FormatterServices.GetUninitializedObject(typeof(BattleUnitModel));
                unit.index = index;
                unit.faction = side;
                unit.speedDiceResult = new List<SpeedDice> { new SpeedDice(), new SpeedDice() };
                unit.cardSlotDetail = new BattlePlayingCardSlotDetail(unit);
                unit.cardSlotDetail.InitCardSlots(2);
                unit.bufListDetail = new BattleUnitBufListDetail(unit);
                unit.passiveDetail = new BattleUnitPassiveDetail(unit);
                return unit;
            }
            var local = Unit(Faction.Player, peer.index);
            var action = new Play { owner = local, card = card, target = Unit(Faction.Enemy, 2) };
            local.cardSlotDetail.cardAry[0] = action;
            // The acting side flips between peers. Unit indices alone are ambiguous.
            var enemy = new Target { target = Unit(Faction.Enemy, 1), targetSlotOrder = 1 };
            var ally = new Target { target = Unit(Faction.Player, 1), targetSlotOrder = 1 };
            action.subTargets.Add(new Target { target = enemy.target });
            var mirrored = new Play { owner = peer, card = card };
            var opposite = new Target { target = Unit(Faction.Player, 1) };
            var same = new Target { target = Unit(Faction.Enemy, 1) };
            mirrored.subTargets.AddRange(new[] { same, opposite });
            peer.cardSlotDetail = new BattlePlayingCardSlotDetail(peer);
            peer.cardSlotDetail.cardAry.Add(mirrored);
            const string selection = "BEPFTU.SubTargetSelect.Selection";
            var select = Bridge.Bind<Action<BattleUnitModel, BattleDiceCardModel, BattleUnitModel, int, int>>(selection, "Toggle");
            var apply = Bridge.Bind<Func<Play, bool>>(selection, "Apply");
            var clear = Bridge.Bind<Action>(selection, "Clear");
            var send = AccessTools.Field(typeof(Extended), "send");
            var targets = AccessTools.Field(typeof(Extended), "targets");
            var realSend = send.GetValue(null);
            var realTargets = targets.GetValue(null);
            var xml = card.XmlData;
            var range = xml.Spec.Ranged;
            var sent = new List<byte[]>();
            void Place(bool accepted) => Extended.AfterPlacement(accepted, Faction.Player, local.index, 0, xml);
            void Apply(byte[] packet)
            {
                using (var r = new BinaryReader(new MemoryStream(packet)))
                {
                    r.BaseStream.Position = 19 + BitConverter.ToUInt16(packet, 17);
                    Extended.ApplyTargets((Extended.Input)packet[4], peer, 0, xml.id, r);
                }
            }
            try
            {
                BattleObjectManager.instance.GetList().Add(local);
                send.SetValue(null, (Func<byte, byte[], bool>)((type, data) => { sent.Add(data); return true; }));
                targets.SetValue(null, null); // Mass selection must work without ExtraKeyword.
                xml.Spec.Ranged = CardRange.FarArea;
                select(local, card, enemy.target, 1, int.MaxValue);
                if (!apply(action)) throw new Exception("Mass selection was not applied.");
                Place(false);
                Place(true);
                if (sent.Count != 0) throw new Exception("Failed placement leaked a selection.");
                apply(action);
                clear();
                if (sent.Count != 0) throw new Exception("Selection sent before its placement.");
                Place(true);
                Place(true);
                Apply(sent.Single());
                if (opposite.targetSlotOrder != 1 || same.targetSlotOrder != 0)
                    throw new Exception("Mass selection changed an unselected ally.");
                xml.Spec.Ranged = CardRange.FarAreaEach;
                opposite.targetSlotOrder = 0;
                same.target.speedDiceResult[1].isControlable = false;
                var packet = Extended.Encode(Extended.Input.Area, local, 0, xml.id, new[] { enemy, ally });
                try { Apply(packet); throw new Exception("Invalid mass die accepted."); }
                catch (InvalidDataException) { }
                if (opposite.targetSlotOrder != 0) throw new Exception("Partial mass selection accepted.");
                same.target.speedDiceResult[1].isControlable = true;
                Apply(packet);
                if (opposite.targetSlotOrder != 1 || same.targetSlotOrder != 1)
                    throw new Exception("Mass selection lost a target.");
                xml.Spec.Ranged = CardRange.Near;
                var group = new List<Target> { enemy };
                targets.SetValue(null, (Func<Play, List<Target>>)(_ => group));
                Extended.AfterSelection(action, true);
                Place(true);
                if (sent.Count != 2 || !sent[1].SequenceEqual(Extended.Encode(Extended.Input.Switch, local, 0, xml.id, group)))
                    throw new Exception("Group selection differs from a Tab switch.");
            }
            finally
            {
                xml.Spec.Ranged = range;
                send.SetValue(null, realSend);
                targets.SetValue(null, realTargets);
                clear();
                BattleObjectManager.instance.GetList().Remove(local);
            }
        }

        internal static void Run()
        {
            ExtendedDice.Bind();
            CheckVoid();
            var source = Page();
            if (Write(source).Length != 0 || Signature(source) != "plain")
                throw new Exception("Unexpected metadata on a standard page.");
            var die = source.DiceBehaviourList[1];
            foreach (string kind in new[] { "Retained", "Guaranteed", "Subtractive", "Linked" })
                Bridge.Method("BEPKeywordSet." + kind + "_Die", "Mark").Invoke(null, new[] { die });
            var coin = Bridge.Bind<Action<DiceBehaviour, int, bool>>("BEPKeywordSet.Coin_Die", "SetDefinition");
            coin(die, -17, true);
            coin(source.DiceBehaviourList[2], 0, false);
            Bridge.Method("BEPKeywordSet.DiceUtilities", "MarkNonStandardDie").Invoke(null,
                new[] { source.DiceBehaviourList[3] });
            var data = Write(source);
            var copy = Read(data);
            if (!Write(copy).SequenceEqual(data) || Signature(copy) == "plain" || Signature(copy) != Signature(source))
                throw new Exception("ExtraDice definition or signature mismatch.");
            if (data[6] != 0 || data[7] != 63 || BitConverter.ToInt32(data, 8) != -17 ||
                data[12] != 16 || BitConverter.ToInt32(data, 13) != 0 || data[17] != 64)
                throw new Exception("Wrong ExtraDice flags or coin values.");
            coin(die, 17, false);
            if (Signature(source) == Signature(copy)) throw new Exception("Coin mutation invisible to StateHash.");
            Reject(data.Take(9).ToArray());
            Reject(data.Concat(new byte[] { 0 }).ToArray());
            data[7] = 32; // Resonance without a coin
            Reject(data);
            data[4] = 5; // Inconsistent die count
            Reject(data);
            var range = AccessTools.Method(typeof(RandomUtil), "Range", new[] { typeof(int), typeof(int) });
            var call = ExtendedDice.SyncCoin(new[] { new CodeInstruction(OpCodes.Call, range) }).Single();
            if (!call.Calls(Bridge.Method("RuinaDuel.Battle.RngShims", "RandomRangeInclusive")))
                throw new Exception("Coin did not use the duel's synchronized RNG.");
        }
    }
}
