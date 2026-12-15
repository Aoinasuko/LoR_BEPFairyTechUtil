using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BEPFTU.Base;
using GameSave;
using HarmonyLib;
using UnityEngine;

namespace BEPFTU.CustomBattleSymbol
{
    internal sealed class SavedSymbol
    {
        internal LorId Id;
        internal GiftPosition Position;
        internal bool Equipped, Visible;
        internal int Fallback;
    }

    internal static class Persistence
    {
        internal const string Key = "bep.fairytechutil.custombattlesymbol.v1";
        private static SaveData unreadable;
        internal static bool Readable => unreadable == null;
        internal static bool Restoring { get; private set; }

        // SwapLibrarian moves the complete unit, including its inventory. Keep state
        // on those objects until native serialization establishes the final roster.
        private static readonly ConditionalWeakTable<GiftInventory, List<SavedSymbol>> Missing =
            new ConditionalWeakTable<GiftInventory, List<SavedSymbol>>();
        private static readonly ConditionalWeakTable<GiftModel, GiftModel> Replaced =
            new ConditionalWeakTable<GiftModel, GiftModel>();

        // A direct inventory copy (e.g. Floor Sparring) keeps its symbols in memory.
        // The game serializer only sees the vanilla-compatible SaveData.
        private static readonly ConditionalWeakTable<SaveData, List<SavedSymbol>> Pending =
            new ConditionalWeakTable<SaveData, List<SavedSymbol>>();

        [HarmonyPatch(typeof(GiftInventory), nameof(GiftInventory.Equip))]
        internal static class TrackReplacement
        {
            internal static void Prefix(GiftInventory __instance, GiftModel gift, out GiftModel __state)
            {
                __state = null;
                if (gift == null || Catalog.Find(gift) == null) return;
                var prior = __instance.GetEquippedList().Find(g => g.ClassInfo.Position == gift.ClassInfo.Position);
                if (prior == null) return;
                if (Catalog.Find(prior) != null) Replaced.TryGetValue(prior, out __state);
                else if (prior.ClassInfo.id > 0) __state = prior;
            }

            internal static void Postfix(GiftModel gift, bool __result, GiftModel __state)
            {
                if (!__result || gift == null || Catalog.Find(gift) == null) return;
                Replaced.Remove(gift);
                if (__state != null) Replaced.Add(gift, __state);
            }
        }

        [HarmonyPatch(typeof(GiftInventory), nameof(GiftInventory.GetSaveData))]
        internal static class ProjectGifts
        {
            internal static void Postfix(GiftInventory __instance, SaveData __result)
            {
                var active = __instance.GetEquippedList();
                var inactive = __instance.GetUnequippedList();
                if (!Missing.TryGetValue(__instance, out var missing) &&
                    !active.Exists(g => Catalog.Find(g) != null) && !inactive.Exists(g => Catalog.Find(g) != null)) return;
                var records = new List<SavedSymbol>();
                var equipped = new List<GiftModel>();
                foreach (var gift in active)
                {
                    var symbol = Catalog.Find(gift);
                    if (symbol == null) { equipped.Add(gift); continue; }
                    var row = new SavedSymbol { Id = symbol.Id, Position = gift.ClassInfo.Position,
                        Equipped = true, Visible = gift.isShowEquipGift };
                    // Only project a gift this librarian actually owned and wore.
                    // An empty native slot is represented by no entry, never ID 0.
                    if (Replaced.TryGetValue(gift, out var prior) && inactive.Contains(prior))
                    {
                        row.Fallback = prior.ClassInfo.id;
                        equipped.Add(prior);
                    }
                    records.Add(row);
                }
                var spare = new SaveData();
                foreach (var gift in inactive)
                {
                    var symbol = Catalog.Find(gift);
                    if (symbol != null)
                        records.Add(new SavedSymbol { Id = symbol.Id, Position = gift.ClassInfo.Position, Visible = gift.isShowEquipGift });
                    else if (!equipped.Contains(gift)) spare.AddToList(new SaveData(gift.ClassInfo.id));
                }
                if (missing != null)
                    foreach (var row in missing)
                    {
                        // A deliberate change to that slot while a provider is absent wins.
                        if (row.Equipped && (records.Exists(r => r.Equipped && r.Position == row.Position) ||
                            EquippedId(__instance, row.Position) != row.Fallback))
                            records.Add(new SavedSymbol { Id = row.Id, Position = row.Position, Visible = row.Visible });
                        else records.Add(row);
                    }
                var worn = new SaveData();
                var hidden = new SaveData();
                foreach (var gift in equipped)
                {
                    worn.AddToList(new SaveData(gift.ClassInfo.id));
                    if (!gift.isShowEquipGift) hidden.AddToList(new SaveData(gift.ClassInfo.id));
                }
                var fields = __result.GetDictionarySelf();
                fields[GiftInventory.save_equipList] = worn;
                fields[GiftInventory.save_unequipList] = spare;
                fields[GiftInventory.save_offList] = hidden;
                Pending.Add(__result, records);
            }
        }

        private static int EquippedId(GiftInventory inventory, GiftPosition position) =>
            inventory.GetEquippedList().Find(g => g.ClassInfo.Position == position)?.ClassInfo.id ?? 0;

        [HarmonyPatch(typeof(UnitDataModel), nameof(UnitDataModel.GetSaveData))]
        internal static class SafeTitles
        {
            internal static void Postfix(SaveData __result)
            {
                if (Catalog.Find(__result.GetInt(UnitDataModel.save_prefixID)) != null)
                    __result.GetDictionarySelf()[UnitDataModel.save_prefixID] = new SaveData(0);
                if (Catalog.Find(__result.GetInt(UnitDataModel.save_postfixID)) != null)
                    __result.GetDictionarySelf()[UnitDataModel.save_postfixID] = new SaveData(0);
            }
        }

        [HarmonyPatch(typeof(GiftInventory), nameof(GiftInventory.LoadFromSaveData))]
        internal static class RestoreGifts
        {
            internal static void Postfix(GiftInventory __instance, SaveData data)
            {
                if (Pending.TryGetValue(data, out var records)) Apply(__instance, records, Catalog.Find);
            }
        }

        internal static void Apply(GiftInventory inventory, List<SavedSymbol> records, Func<LorId, SymbolDefinition> resolve)
        {
            Missing.Remove(inventory);
            foreach (var row in records)
            {
                var definition = resolve(row.Id);
                if (definition == null)
                {
                    Missing.GetOrCreateValue(inventory).Add(row);
                    continue;
                }
                var gift = new GiftModel(definition.Info);
                if (!inventory.AddGift(gift)) continue;
                if (row.Equipped && EquippedId(inventory, gift.ClassInfo.Position) == row.Fallback)
                    inventory.Equip(gift);
                gift.isShowEquipGift = row.Visible;
            }
        }

        // Use exactly the rows emitted by Ruina, including unopened librarian slots.
        // Reading the current order at save time also handles rollback of a failed swap.
        private static void Visit(SaveData root, Action<string, int, SaveData> visitor)
        {
            var floors = root.GetData("floorList");
            if (floors == null) return;
            foreach (var floor in floors.GetDictionarySelf())
            {
                var units = floor.Value.GetData(LibraryFloorModel.save_unitList);
                if (units == null) continue;
                int index = 0;
                foreach (SaveData unit in units)
                {
                    var gifts = unit.GetData(UnitDataModel.save_giftInventory);
                    if (gifts != null) visitor(floor.Key, index, gifts);
                    index++;
                }
            }
        }

        internal static void Save(SaveData root, string folder = null)
        {
            if (ExplorationServices.Active) return;
            var marker = unreadable;
            if (Readable)
            {
                var archive = new SymbolArchive();
                archive.Unlocks.UnionWith(LibraryUnlocks.Current);
                Visit(root, (floor, index, gifts) =>
                {
                    if (Pending.TryGetValue(gifts, out var rows)) archive.Units.Add((floor, index), rows);
                });
                if (archive.Units.Count > 0 || archive.Unlocks.Count > 0)
                    marker = new SaveData(archive.Write(folder ?? ModPaths.SaveFolder("CustomBattleSymbol")));
            }
            var storage = root.GetData("customStorage");
            if (storage == null && marker == null) return;
            if (storage == null) root.AddData("customStorage", storage = new SaveData());
            storage.GetDictionarySelf().Remove(Key);
            if (marker != null) storage.AddData(Key, marker);
        }

        internal static void Load(SaveData root, string folder = null)
        {
            if (ExplorationServices.Active) return;
            LibraryUnlocks.Reset();
            unreadable = root.GetData("customStorage")?.GetData(Key);
            if (unreadable == null) return;
            var archive = SymbolArchive.Read(folder ?? ModPaths.SaveFolder("CustomBattleSymbol"), unreadable.GetStringSelf());
            Visit(root, (floor, index, gifts) =>
            {
                Pending.Remove(gifts);
                if (archive.Units.TryGetValue((floor, index), out var rows)) Pending.Add(gifts, rows);
            });
            LibraryUnlocks.Current.UnionWith(archive.Unlocks);
            unreadable = null;
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
        private static class ResetLibrary
        {
            private static void Prefix()
            {
                if (ExplorationServices.Active) return;
                LibraryUnlocks.Reset();
                unreadable = null;
            }
        }

        [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.SavePlayData))]
        private static class SaveLibrary
        {
            private static void Prefix(SaveData savedata) => Save(savedata);
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.LoadFromSaveData))]
        private static class LoadLibrary
        {
            // PageAppend can replace the entire SaveData tree. Bind the final gift
            // rows before Ruina equips books and checks their attribution budgets.
            [HarmonyAfter(ModPaths.PackageId + ".pageappend")]
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(SaveData data)
            {
                Restoring = true;
                try { Load(data); }
                catch (Exception error)
                {
                    // Keep the link so a recovered file can still be read later.
                    Debug.LogError("[BEPFTU.CustomBattleSymbol] Could not read the linked symbol save. " + error);
                }
            }

            private static void Postfix() => LibraryUnlocks.ApplyAll();
            private static void Finalizer() => Restoring = false;
        }
    }
}
