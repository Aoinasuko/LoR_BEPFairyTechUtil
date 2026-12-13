using System;
using System.Collections.Generic;
using System.IO;
using BEPFTU.Base;
using GameSave;
using HarmonyLib;

namespace BEPFTU.RuinaDuelPatch
{
    internal static class Accessories
    {
        private const string Activation = "BEPLibraryShop.AccessoryActivation";

        internal static void Install(Harmony harmony)
        {
            // Hermes loads only the enabled modules. The Shop initializer may run
            // after this patch, so resolve Current at composition time.
            if (Bridge.Type(Activation) == null) return;
            harmony.Patch(Bridge.Method(Activation, "TryEnter"),
                transpiler: new HarmonyMethod(typeof(Accessories), nameof(SyncChance)));
        }

        // AccessoryActivation is outside RuinaDuel's normal ability scan. Its own
        // RangeInt shim delegates back to Unity outside synchronized gameplay.
        internal static IEnumerable<CodeInstruction> SyncChance(IEnumerable<CodeInstruction> instructions)
        {
            var range = typeof(UnityEngine.Random).GetMethod("Range", new[] { typeof(int), typeof(int) });
            var synced = Bridge.Method("RuinaDuel.Battle.RngShims", "RangeInt");
            bool found = false;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(range))
                {
                    instruction.operand = synced;
                    found = true;
                }
                yield return instruction;
            }
            if (!found) throw new InvalidOperationException("Unsupported Shop accessory chance calculation.");
        }

        internal static void Write(BookModel book, SaveData data)
        {
            var id = SparringEquipment.Current?.EquippedId(book);
            if (id == null) return;
            var slot = new SaveData();
            slot.AddData("package", new SaveData(id.packageId));
            slot.AddData("id", new SaveData(id.id));
            data.AddData("accessory", slot);
        }

        internal static void Read(BookModel book, SaveData data)
        {
            var slot = data.GetData("accessory");
            LorId id = null;
            if (slot != null)
            {
                var package = slot.GetData("package");
                var number = slot.GetData("id");
                if (slot.GetDataType() != SaveDataType.Dictionary ||
                    package?.GetDataType() != SaveDataType.String || string.IsNullOrWhiteSpace(package.GetStringSelf()) ||
                    number?.GetDataType() != SaveDataType.Int || number.GetIntSelf() < 0)
                    throw new InvalidDataException("Invalid accessory page ID.");
                id = new LorId(package.GetStringSelf(), number.GetIntSelf());
            }

            var shop = SparringEquipment.Current;
            if (shop == null)
            {
                if (id != null) throw new InvalidDataException("Enable B.E.P Fairy Tech Util's Shop to use accessory pages.");
                return;
            }

            // Attach uses a weak, non-inventory slot on the newly built peer book.
            // Even an empty slot must override a default from the enemy deck XML.
            if (!shop.Attach(book, id))
                throw new InvalidDataException("Accessory page unavailable: " + id);
        }
    }
}
