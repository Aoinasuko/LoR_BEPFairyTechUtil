using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPFTU.RuinaDuelPatch
{
    internal static class GeneratedTests
    {
        private const string Explore = "bep.fairytechutil.pageexplorationbattle";
        private const string Recipe = "bep.pageappend";
        private const string Codec = "RuinaDuel.Net.CompositionCodec";
        private const string Duel = "RuinaDuel.Battle.Composition";

        private static SaveData Zip(string xml)
        {
            var bytes = Encoding.UTF8.GetBytes(xml);
            using (var output = new MemoryStream())
            {
                using (var zip = new GZipStream(output, CompressionMode.Compress, true)) zip.Write(bytes, 0, bytes.Length);
                return new SaveData(Convert.ToBase64String(output.ToArray()));
            }
        }

        private static void Require(bool success, string error)
        {
            if (!success) throw new Exception(error);
        }

        private static SaveData Receive(SaveData source)
        {
            var saved = Bridge.Method(Duel, "NormalizeLorIds").Invoke(null, new object[] { source, new List<string>() });
            var bytes = Bridge.Method(Codec, "EncodeUnits").Invoke(null, new object[] { new List<SaveData> { (SaveData)saved } });
            var rows = (List<SaveData>)Bridge.Method(Codec, "DecodeUnits").Invoke(null, new[] { bytes });
            return (SaveData)Bridge.Method(Duel, "DenormalizeLorIds").Invoke(null, new object[] { rows[0] });
        }

        internal static void Run()
        {
            GeneratedPages.Bind();
            var archive = (SaveData)AccessTools.Field(Bridge.Type("BEPFTU.PageExplorationBattle.CampaignCatalog"), "archive")
                .GetValue(null);
            var recipes = (IDictionary)AccessTools.Field(Bridge.Type("BEPPageAppend.CompositionStore"), "Recipes").GetValue(null);
            var temporary = (IDictionary)AccessTools.Field(Bridge.Type("BEPPageAppend.PageInscriptionApi"),
                "Temporary").GetValue(null);
            var sparring = (Base.SparringPages)Activator.CreateInstance(Bridge.Type("BEPPageAppend.SparringPageProvider"), true);
            var books = (IDictionary)AccessTools.Field(typeof(BookXmlList), "_dictionary").GetValue(Singleton<BookXmlList>.Instance);
            var material = new BookXmlInfo { _id = 908070 };
            books.Add(material.id, material);
            Base.SparringPages.Current = sparring;
            try
            {
                archive.AddData("B31", Zip("<GeneratedBook Id='31' Danger='4' Name='Core' Skin='Rat' Hp='70' Break='30' SpeedDice='2'/>"));
                archive.AddData("C32", Zip("<GeneratedCard Id='32' Danger='4' Name='Roll' Cost='2'>" +
                    "<Effect When='Use' Action='Draw' Amount='1' Points='6' Recollection='2'/>" +
                    "<Die Detail='Slash' Trait='Linked' Min='2' Max='6'/></GeneratedCard>"));
                var recipe = new SaveData();
                recipe.AddData("slot", new SaveData(1));
                recipe.AddData("mode", new SaveData(0));
                recipe.AddData("name", new SaveData("Inscription"));
                recipe.AddData("forbidden", new SaveData(1));
                foreach (string key in new[] { "base", "material" })
                {
                    recipe.AddData(key + "Pid", new SaveData(Explore));
                    recipe.AddData(key + "Id", new SaveData(32));
                    recipe.AddData(key + "Die", new SaveData(-1));
                }
                recipes.Add(1, Bridge.Method("BEPPageAppend.CompositionStore+Recipe", "Decode")
                    .Invoke(null, new object[] { recipe }));
                var book = new BookModel(new BookXmlInfo { workshopID = Explore, _id = 31 });
                sparring.ApplyFusion(book, new Base.SparringFusion
                {
                    Material = material.id, Name = "Fused", Forbidden = true, Hp = 97, Break = 62,
                    Resistance = -1, ResistValue = AtkResist.Normal, Passives = new List<LorId>()
                });
                book.GetDeckAll_nocopy()[3].GetCardList_nocopy().Add(new DiceCardXmlInfo { workshopID = Recipe, _id = 1 });
                var source = new SaveData();
                source.AddData("book", book.GetSaveData());
                var slots = new SaveData();
                var passive = new SaveData();
                passive.AddData("curPkg", new SaveData("@bep.pageappend.lore." + Recipe));
                passive.AddData("curId", new SaveData(1));
                slots.AddToList(passive);
                source.AddData("passiveSlots", slots);
                GeneratedPages.Export(book, source);
                var exported = source.GetData("generated");
                Require(exported.GetData("C32") != null && exported.GetData("R1") != null &&
                    exported.GetData("B31") != null && exported.GetData("fusion") != null &&
                    exported.GetDictionarySelf().Count == 4, "Wrong recipe dependencies.");

                var bad = Receive(source);
                bad.GetData("generated").GetData("R1").GetDictionarySelf()["basePid"] = new SaveData(Recipe);
                bad.GetData("generated").GetData("R1").GetDictionarySelf()["baseId"] = new SaveData(1);
                try { GeneratedPages.Import(bad, true); throw new Exception("Cyclic recipe accepted."); }
                catch (InvalidDataException) { }
                GeneratedPages.Clear();

                foreach (bool host in new[] { false, true })
                {
                    var peer = Receive(source);
                    GeneratedPages.Import(peer, host);
                    int start = host ? 1000000000 : 1500000000;
                    Require(LorId.LoadFromSaveData(peer.GetData("book").GetData("id")) == new LorId(Explore, start + 31),
                        "Wrong generated key page ID.");
                    foreach (var slot in peer.GetData("book").GetData("deck4"))
                        Require(LorId.LoadFromSaveData(slot) == new LorId(Recipe + ".temporary", start + 1),
                            "Wrong fourth deck alias.");
                    Require(GeneratedPages.TryCard(new LorId(Explore, start + 32), out var roll) &&
                        (bool)Bridge.Method("BEPKeywordSet.Linked_Die", "IsLinked").Invoke(null,
                            new object[] { roll.DiceBehaviourList[0] }), "Generated die marker missing.");
                    var wait = new object[] { roll.id, 0 };
                    Require((bool)Bridge.Method("BEPKeywordSet.Page_Keywords", "TryGetRecollectionWait").Invoke(null, wait)
                        && (int)wait[1] == 2 && roll.Script.Contains("Draw"), "Recollection or generated script missing.");
                    var basis = new BookXmlInfo { workshopID = Explore, _id = start + 31 };
                    var detached = new BookModel(basis);
                    GeneratedPages.Rebuild(detached, peer);
                    Require(detached.HP == 97 && detached.Break == 62 && detached.ClassInfo != basis &&
                        basis.EquipEffect.Hp != 97, "Key page fusion was not detached correctly.");
                    foreach (var row in peer.GetData("passiveSlots"))
                        Require(row.GetString("curPkg") == "@bep.pageappend.lore." + Recipe + ".temporary" &&
                            row.GetInt("curId") == start + 1, "Legacy passive's page ID was not mapped.");
                    Require(GeneratedPages.TryCard(new LorId(Recipe + ".temporary", start + 1), out var restored) &&
                        restored.workshopName == "Inscription" &&
                        sparring.Sources(restored).Length == 2,
                        "Detached inscription lost its sources.");
                    var registration = temporary[start + 1];
                    Require(registration != null &&
                        (string)AccessTools.Field(registration.GetType(), "Owner").GetValue(registration) == Entry.Id,
                        "The temporary inscription is not owned by the integrated patch.");
                }
                GeneratedPages.Clear();
                Require(!GeneratedPages.TryCard(new LorId(Explore, 1000000032), out _) &&
                    !temporary.Contains(1000000001) && !temporary.Contains(1500000001) &&
                    archive.GetDictionarySelf().Count == 2 && recipes.Count == 1, "Catalog isolation failed.");
                Require(!(bool)Bridge.Method("BEPKeywordSet.Page_Keywords", "TryGetRecollectionWait")
                    .Invoke(null, new object[] { new LorId(Explore, 1000000032), 0 }), "Temporary keyword leaked.");
            }
            finally
            {
                GeneratedPages.Clear();
                recipes.Remove(1);
                books.Remove(material.id);
                archive.GetDictionarySelf().Remove("C32");
                archive.GetDictionarySelf().Remove("B31");
                Base.SparringPages.Current = null;
            }
        }
    }
}
