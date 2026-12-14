using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPFTU.RuinaDuelPatch
{
    internal static class PatchTests
    {
        private const string Masters = "RuinaDuel.Battle.MasterDefinitions";
        private const string Duel = "RuinaDuel.Battle.Composition";
        private const string Codec = "RuinaDuel.Net.CompositionCodec";

        internal static void Run()
        {
            var harmony = new Harmony(Entry.Id);
            if (harmony.Id != Base.ModPaths.PackageId + ".ruinaduelpatch")
                throw new Exception("The duel patch must use Util's Harmony ID.");
            GeneratedPages.Install(harmony);
            Accessories.Install(harmony);
            Composition.Install(harmony);
            Extended.Install(harmony);
            ExtendedTests.CheckDelivery();
            CheckSharedMods();
            CheckPackageCollision();
            CheckLookupOrder();
            Console.WriteLine("Installed " + harmony.GetPatchedMethods().Count() + " patches.");

            var card = new DiceCardXmlInfo { _id = 99, DiceBehaviourList = { new DiceBehaviour() } };
            var encode = Bridge.Bind<Func<DiceCardXmlInfo, string>>(Masters, "EncodeCard");
            var decode = Bridge.Bind<Func<string, DiceCardXmlInfo>>(Masters, "DecodeCard");
            var plain = encode(card);
            Bridge.Bind<Action<DiceBehaviour, int, bool>>("BEPKeywordSet.Coin_Die", "SetDefinition")
                (card.DiceBehaviourList[0], -8, true);
            var marked = encode(card);
            if (plain == marked || encode(decode(marked)) != marked || encode(decode(plain)) != plain)
                throw new Exception("Actual RuinaDuel master codec lost ExtraDice information.");
            var librarian = (UnitDataModel)FormatterServices.GetUninitializedObject(typeof(UnitDataModel));
            var book = new BookModel(new BookXmlInfo { _id = 123 });
            AccessTools.Field(typeof(UnitDataModel), "_bookItem").SetValue(librarian, book);
            var unit = (SaveData)AccessTools.Method(typeof(Composition), "WriteUnit").Invoke(null,
                new object[] { new SaveData(), new List<string>(), librarian, true });
            var bytes = Bridge.Bind<Func<List<SaveData>, byte[]>>(Codec, "EncodeUnits")(new List<SaveData> { unit });
            var copy = Bridge.Bind<Func<byte[], List<SaveData>>>(Codec, "DecodeUnits")(bytes).Single();
            var metadata = copy.GetData("bep.fairytechutil.ruinaduelpatch.v1");
            if (metadata == null || metadata.GetString("features") != Composition.Features ||
                !Composition.Features.Split(',').Contains("PageAppend") ||
                !Composition.Features.Split(',').Contains("SubTargetSelect"))
                throw new Exception("Missing integrated duel metadata or active features.");
            // A standalone CLR process has no Unity frame clock or Steam lobby.
            AccessTools.Field(typeof(Composition), "isHost").SetValue(null, (Func<bool>)(() => true));
            var import = AccessTools.Method(typeof(Composition), "ImportPeer");
            import.Invoke(null, new object[] { copy });
            Reject(new SaveData());
            metadata.GetDictionarySelf()["features"] = new SaveData("Base");
            Reject(copy);
            void Reject(SaveData invalid)
            {
                try { import.Invoke(null, new object[] { invalid }); }
                catch (TargetInvocationException e) when (e.InnerException is InvalidDataException) { return; }
                throw new Exception("Missing or incompatible peer metadata accepted.");
            }
            var foreign = Bridge.Bind<Func<string, HashSet<string>, bool>>(Duel, "IsForeign");
            var allowed = new HashSet<string> { "bep.fairytechutil" };
            if (foreign("bep.pageappend", allowed) ||
                foreign("@bep.pageappend.lore.bep.fairytechutil.pageexplorationbattle", allowed) ||
                !foreign("@bep.pageappend.lore.other", allowed) || !foreign("bep.other", allowed))
                throw new Exception("Invalid virtual package handling.");
        }

        private static void CheckSharedMods()
        {
            var shared = (HashSet<string>)AccessTools.Field(Bridge.Type("RuinaDuel.Net.P2PTransport"),
                "AllowedPackages").GetValue(null);
            var gate = Bridge.Method(Duel, "ValidateForeignPackages");
            var args = new object[] { shared, null };
            var saved = shared.ToArray();
            var singleton = AccessTools.Field(typeof(Singleton<StageController>), "_instance");
            var stage = singleton.GetValue(null);
            try
            {
                singleton.SetValue(null, FormatterServices.GetUninitializedObject(typeof(StageController)));
                shared.Clear();
                shared.Add(Base.ModPaths.PackageId);
                if (!(bool)gate.Invoke(null, args))
                    throw new Exception("The integrated feature incorrectly required a standalone mod.");
                shared.Clear();
                shared.Add(Entry.Id);
                if ((bool)gate.Invoke(null, args) || (string)args[1] != "B.E.P Fairy Tech Util")
                    throw new Exception("A Harmony ID was accepted instead of the shared Util package.");
            }
            finally
            {
                shared.Clear();
                shared.UnionWith(saved);
                singleton.SetValue(null, stage);
            }
        }

        private static void CheckPackageCollision()
        {
            var game = Singleton<SaveManager>.Instance;
            var reverse = (Dictionary<int, string>)AccessTools.Field(typeof(SaveManager),
                "_packageIdTableReverse").GetValue(game);
            var previous = game.ConvertPackageIdToInt("previous");
            reverse.TryGetValue(2, out var original);
            reverse[2] = "stale.package";
            try
            {
                var id = new LorId("bep.fairytechutil.pageexplorationbattle", 800031);
                SaveData wire;
                using (new PackageScope())
                    wire = Bridge.Bind<Func<SaveData, List<string>, SaveData>>(Duel, "NormalizeLorIds")
                        (id.GetSaveData(), new List<string>());
                using (new PackageScope())
                {
                    var saved = Bridge.Bind<Func<SaveData, SaveData>>(Duel, "DenormalizeLorIds")(wire);
                    if (LorId.LoadFromSaveData(saved) != id) throw new Exception("Stale package mapping used.");
                }
                if (game.ConvertIntToPackageId(2) != "stale.package" ||
                    game.ConvertPackageIdToInt("previous") != previous)
                    throw new Exception("Overwrote the game's package tables.");
            }
            finally
            {
                if (original != null) reverse[2] = original;
                else reverse.Remove(2);
            }
        }

        private static void CheckLookupOrder()
        {
            const string isolation = "BEPFTU.PageExplorationBattle.Isolation+Lookup";
            const string package = "bep.fairytechutil.pageexplorationbattle";
            var util = new Harmony("test.exploration");
            util.PatchAll(Bridge.Type(isolation + "Book"));
            util.PatchAll(Bridge.Type(isolation + "Card"));
            var local = new BookXmlInfo { workshopID = package, _id = 42 };
            var peer = new BookXmlInfo { workshopID = package, _id = 1000000042 };
            var card = new DiceCardXmlInfo { workshopID = package, _id = 1000000043 };
            var archive = (Dictionary<int, BookXmlInfo>)AccessTools.Field(
                Bridge.Type("BEPFTU.PageExplorationBattle.CampaignCatalog"), "Books").GetValue(null);
            archive.Add(42, local);
            ((Dictionary<LorId, BookXmlInfo>)AccessTools.Field(typeof(GeneratedPages), "Books")
                .GetValue(null)).Add(peer.id, peer);
            ((Dictionary<LorId, DiceCardXmlInfo>)AccessTools.Field(typeof(GeneratedPages), "Cards")
                .GetValue(null)).Add(card.id, card);
            try
            {
                var list = Singleton<BookXmlList>.Instance;
                if (list.GetData(local.id, true) != local || list.GetData(peer.id, true) != peer ||
                    ItemXmlDataList.instance.GetCardItem(card.id, true) != card)
                    throw new Exception("An exploration lookup overwrote a valid duel or campaign page.");
            }
            finally
            {
                archive.Remove(42);
                GeneratedPages.Clear();
                util.UnpatchSelf();
            }
        }
    }
}
