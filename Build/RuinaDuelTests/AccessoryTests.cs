using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using GameSave;
using HarmonyLib;

namespace BEPFTU.RuinaDuelPatch
{
    internal static class AccessoryTests
    {
        private const string Shop = "BEPLibraryShop.";
        private const string Codec = "RuinaDuel.Net.CompositionCodec";
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static object Create(string name, params object[] args) =>
            Activator.CreateInstance(Bridge.Type(Shop + name), Instance, null, args, null);

        private static BookModel Book() => (BookModel)FormatterServices.GetUninitializedObject(typeof(BookModel));

        private static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        private static void Reject(SaveData data)
        {
            try { Accessories.Read(Book(), data); }
            catch (InvalidDataException) { return; }
            throw new Exception("Unexpectedly accepted an invalid or unavailable accessory page.");
        }

        internal static void Run()
        {
            var empty = new SaveData();
            Accessories.Write(Book(), empty);
            Check(empty.GetData("accessory") == null, "Shop disabled but accessory data present.");
            Accessories.Read(Book(), empty);
            var bad = new SaveData();
            bad.AddData("accessory", new SaveData("bad"));
            Reject(bad);

            // Use the packaged Shop catalog and scripts without loading any user's save.
            var api = (Base.SparringEquipment)Create("SparringAccessories");
            var ready = Bridge.Method(Shop + "Entry", "set_Ready");
            var catalog = (IDictionary)Bridge.Type(Shop + "ShopCatalog")
                .GetField("accessories", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var id = new LorId("bep.libraryshop", 205);
            var def = Create("AccessoryDef");
            def.GetType().GetField("Id", Instance).SetValue(def, id);
            def.GetType().GetField("ScriptId", Instance).SetValue(def, "205");
            def.GetType().GetField("PackageScripts", Instance).SetValue(def,
                Create("AccessoryScripts", id.packageId, Environment.CurrentDirectory));
            var save = new SaveData();
            catalog.Add(id, def);
            try
            {
                Base.SparringEquipment.Current = api;
                ready.Invoke(null, new object[] { true });
                var unequipped = Book();
                Accessories.Read(unequipped, empty);
                Check((bool)Bridge.Method(Shop + "SparringAccessories", "IsCopy").Invoke(null, new[] { unequipped }),
                    "An empty slot did not override the enemy deck.");

                var source = Book();
                Check(api.Attach(source, id), "Equip failed.");
                Accessories.Write(source, save);
                var packet = Bridge.Method(Codec, "EncodeUnits").Invoke(null, new object[] { new List<SaveData> { save } });
                var received = ((List<SaveData>)Bridge.Method(Codec, "DecodeUnits").Invoke(null, new[] { packet }))[0];
                var peer = Book();
                Accessories.Read(peer, received);
                Check(api.EquippedId(peer) == id, "ID mismatch.");

                var wearer = (UnitDataModel)FormatterServices.GetUninitializedObject(typeof(UnitDataModel));
                typeof(UnitDataModel).GetField("_bookItem", Instance).SetValue(wearer, peer);
                typeof(UnitDataModel).GetField("_enemyUnitId", Instance).SetValue(wearer, new LorId(20));
                var effect = Bridge.Method(Shop + "AccessoryBattle", "Stats").Invoke(null, new[] { wearer });
                Check((int)Bridge.Method(Shop + "AccessoryEffect", "GetMaxHpBonus").Invoke(effect, new[] { wearer }) == 4,
                    "Accessory #205 should add 4 HP on the enemy side.");

                received.GetData("accessory").GetDictionarySelf()["id"] = new SaveData(9999);
                Reject(received);
            }
            finally
            {
                catalog.Remove(id);
                Base.SparringEquipment.Current = null;
                ready.Invoke(null, new object[] { false });
            }
            Reject(save);

            var method = Bridge.Method(Shop + "AccessoryActivation", "TryEnter");
            var rng = Bridge.Method("RuinaDuel.Battle.RngShims", "RangeInt");
            var result = Accessories.SyncChance(PatchProcessor.GetOriginalInstructions(method));
            Check(result.Count(instruction => instruction.Calls(rng)) == 1, "Accessory RNG was not redirected.");
        }
    }
}
