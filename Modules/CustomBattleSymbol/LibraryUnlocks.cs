using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BEPFTU.Base;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPFTU.CustomBattleSymbol
{
    internal static class LibraryUnlocks
    {
        // Ruina saves every slot, including locked librarians on unopened floors.
        // Keep the purchase separate from individual rewards and temporary copies.
        private static readonly AccessTools.FieldRef<LibraryModel, List<LibraryFloorModel>> Floors =
            typeof(LibraryModel).FieldRefAccess<List<LibraryFloorModel>>("_floorList");
        private static readonly AccessTools.FieldRef<LibraryFloorModel, List<UnitDataModel>> Units =
            typeof(LibraryFloorModel).FieldRefAccess<List<UnitDataModel>>("_unitDataList");
        private static readonly ConditionalWeakTable<LibraryModel, HashSet<LorId>> Purchases =
            new ConditionalWeakTable<LibraryModel, HashSet<LorId>>();
        private static IEnumerable<UnitDataModel> Roster => Floors(LibraryModel.Instance).SelectMany(floor => Units(floor));

        internal static HashSet<LorId> Current => Purchases.GetOrCreateValue(LibraryModel.Instance);
        internal static void Reset() => Purchases.Remove(LibraryModel.Instance);
        internal static bool IsUnlocked(LorId id) =>
            id != null && !ExplorationServices.Active && Current.Contains(id);

        internal static bool CanUnlock() =>
            !ExplorationServices.Active && Persistence.Readable && !Persistence.Restoring && Roster.Any();

        // Shop calls the returned undo action if any later purchase or the save fails.
        internal static Action Unlock(LorId id)
        {
            var symbol = Catalog.Find(id);
            if (symbol == null || !CanUnlock()) return null;
            var purchases = Current;
            if (!purchases.Add(symbol.Id)) return null;
            var added = new List<(GiftInventory Inventory, GiftModel Gift)>();
            void Undo()
            {
                if (added == null) return;
                foreach (var pair in added) pair.Inventory.GetUnequippedList().Remove(pair.Gift);
                purchases.Remove(symbol.Id);
                added = null;
            }
            try
            {
                foreach (var unit in Roster)
                {
                    var inventory = unit?.giftInventory;
                    if (inventory == null) { Undo(); return null; }
                    if (inventory.AlreadyGained(symbol.Info)) continue;
                    var gift = new GiftModel(symbol.Info);
                    added.Add((inventory, gift));
                    if (!inventory.AddGift(gift)) { Undo(); return null; }
                }
                return Undo;
            }
            catch (Exception error)
            {
                Undo();
                Catalog.Warn("Could not unlock " + id, error);
                return null;
            }
        }

        // Run after the per-librarian records so a previously worn gift keeps its
        // original equipment, visibility and native fallback.
        internal static void ApplyAll()
        {
            if (ExplorationServices.Active || Current.Count == 0) return;
            foreach (var unit in Roster) Apply(unit);
        }

        private static void Apply(UnitDataModel unit)
        {
            foreach (var id in Current)
                if (!BattleSymbols.HasSymbol(unit, id)) BattleSymbols.TryGrant(unit, id);
        }

        [HarmonyPatch(typeof(LibraryModel), "AddFloor")]
        private static class NewFloor
        {
            private static void Postfix(LibraryModel __instance)
            {
                if (__instance == LibraryModel.Instance && !Persistence.Restoring) ApplyAll();
            }
        }

        [HarmonyPatch(typeof(LibraryFloorModel), nameof(LibraryFloorModel.AddNewUnit))]
        private static class Recruit
        {
            private static void Postfix(LibraryFloorModel __instance, UnitDataModel __result) =>
                ApplyRecruit(__instance, __result);
        }

        [HarmonyPatch(typeof(LibraryFloorModel), nameof(LibraryFloorModel.SetUnitData))]
        internal static class Replace
        {
            private static void Postfix(LibraryFloorModel __instance, UnitDataModel data) =>
                ApplyRecruit(__instance, data);
        }

        private static void ApplyRecruit(LibraryFloorModel floor, UnitDataModel unit)
        {
            if (ExplorationServices.Active || Persistence.Restoring || Current.Count == 0 ||
                !Floors(LibraryModel.Instance).Contains(floor)) return;
            Apply(unit);
        }
    }
}
