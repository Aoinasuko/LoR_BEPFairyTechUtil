using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    internal static class CreatedPageInventory
    {
        // InventoryModel.GetSaveData serializes this field. Mods can change what
        // GetCardCount and GetCardListOrigin report without changing the saved stock.
        private static readonly FieldInfo CardList = AccessTools.Field(typeof(InventoryModel), "_cardList");
        private static readonly MethodInfo AddCard = AccessTools.Method(typeof(InventoryModel),
            nameof(InventoryModel.AddCard), new[] { typeof(LorId), typeof(int) });
        internal static List<DiceCardItemModel> Stock(InventoryModel inventory) =>
            (List<DiceCardItemModel>)CardList.GetValue(inventory);

        internal sealed class Snapshot
        {
            private readonly DiceCardItemModel[] rows;
            private readonly int[] counts;

            internal Snapshot(List<DiceCardItemModel> stock)
            {
                rows = stock.ToArray();
                counts = rows.Select(row => row.num).ToArray();
            }

            internal bool Unchanged(List<DiceCardItemModel> stock)
            {
                if (stock.Count != rows.Length) return false;
                for (int i = 0; i < rows.Length; i++)
                    if (!ReferenceEquals(stock[i], rows[i]) || rows[i].num != counts[i]) return false;
                return true;
            }

            internal void Restore(InventoryModel inventory)
            {
                var stock = Stock(inventory);
                for (int i = 0; i < rows.Length; i++) rows[i].num = counts[i];
                stock.Clear();
                stock.AddRange(rows);
            }
        }

        internal static int Count(List<DiceCardItemModel> stock, LorId id) =>
            stock?.Find(row => row.ClassInfo?.id == id)?.num ?? 0;

        private static bool ValidDefinition(LorId id, DiceCardXmlInfo card) =>
            card.id == id && CompositionStore.IsRegistered(card) && !card.isError && card.optionList != null && !card.optionList.Contains(CardOption.Basic) &&
            !card.optionList.Contains(CardOption.NoInventory) && ReferenceEquals(card, ItemXmlDataList.instance.GetCardItem(id, true));

        internal static IEnumerable<DiceCardXmlInfo> OwnedInscriptions()
        {
            var stock = Stock(Singleton<InventoryModel>.Instance);
            if (stock == null) yield break;
            foreach (var row in stock)
            {
                var page = row.ClassInfo;
                if (row.num > 0 && page?.workshopID == Entry.PackageId && ValidDefinition(page.id, page))
                    yield return page;
            }
        }

        private static bool TryFindStack(List<DiceCardItemModel> stock, DiceCardXmlInfo page, out DiceCardItemModel match)
        {
            match = null;
            var id = page.id;
            foreach (var row in stock)
            {
                if (row.ClassInfo?.id != id) continue;
                if (match != null || !ReferenceEquals(row.ClassInfo, page) || row.num < 0) return false;
                match = row;
            }
            return true;
        }

        private static void SetOwnedCount(List<DiceCardItemModel> stock, DiceCardXmlInfo page, DiceCardItemModel existing, int count)
        {
            if (existing != null)
            {
                existing.num = count;
                return;
            }
            var row = new DiceCardItemModel(page) { num = count };
            int index = stock.FindIndex(other => SortUtil.CardItemCompByCost(row, other) < 0);
            stock.Insert(index < 0 ? stock.Count : index, row);
        }

        internal static void Add(InventoryModel inventory, LorId id, int quantity, CreationDiagnostic attempt)
        {
            if (!CompositionStore.TryGetRegistered(id, out var page) || quantity < 0 || (quantity == 0 && attempt != null))
            {
                if (attempt != null)
                {
                    attempt.Detail("result.issue", "No matching player recipe or invalid grant quantity");
                    throw new InvalidOperationException(L10n.Get("CoreAddToLibraryFailed"));
                }
                inventory.AddCard(id, quantity);
                return;
            }
            var stock = Stock(inventory);
            attempt?.Stage("check-result-stock");
            if (!ValidDefinition(id, page) || !TryFindStack(stock, page, out var previous))
            {
                if (attempt != null)
                {
                    attempt.Detail("result.issue", "Conflicting, ineligible or missing registered definition or stock row");
                    throw new InvalidOperationException(L10n.Get("CoreAddToLibraryFailed"));
                }
                inventory.AddCard(id, quantity);
                return;
            }
            int expected = checked((previous?.num ?? 0) + quantity);
            attempt?.Detail("result.before", previous?.num ?? 0);
            attempt?.Detail("result.expected", expected);
            // NoGrind replaces the quantity inside AddCard itself. Crafting, loading and
            // returning an owned copy from a deck must all use the exact quantity supplied.
            if (Harmony.GetPatchInfo(AddCard)?.Transpilers.Any(p => p.owner == "LoR.uGuardian.NoGrind") == true)
            {
                attempt?.Stage("add-result-exact-stock", typeof(CreatedPageInventory), nameof(SetOwnedCount));
                SetOwnedCount(stock, page, previous, expected);
                return;
            }
            var before = new Snapshot(stock);
            attempt?.Stage("add-result", typeof(InventoryModel), nameof(InventoryModel.AddCard), typeof(LorId), typeof(int));
            inventory.AddCard(id, quantity);

            var live = Stock(inventory);
            attempt?.Stage("verify-added-result", typeof(InventoryModel), nameof(InventoryModel.AddCard), typeof(LorId), typeof(int));
            if (ValidDefinition(id, page) && TryFindStack(live, page, out var added))
            {
                if (added?.num == expected) return;
                // Only recover a complete no-op. An overgrant, redirected grant, or
                // replacement stack needs diagnosis, not a second grant.
                if (ReferenceEquals(live, stock) && before.Unchanged(live))
                {
                    SetOwnedCount(live, page, previous, expected);
                    attempt?.Detail("result.recovery", "Applied the missing quantity to unchanged physical stock");
                    return;
                }
            }
            if (attempt == null) return; // Preserve another mod's grant outside a crafting transaction.
            attempt.Detail("result.observedInStock", Count(live, id));
            attempt.RelatedCall(typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool));
            attempt.RelatedCall(typeof(InventoryModel), nameof(InventoryModel.GetCardCount), typeof(LorId));
            try { attempt.Detail("result.observedByGetCardCount", inventory.GetCardCount(id)); }
            catch (Exception lookup) { attempt.Detail("result.counterError", lookup); }
            throw new InvalidOperationException(L10n.Get("CoreAddToLibraryFailed"));
        }

        private static void AddFromGame(InventoryModel inventory, LorId id, int quantity) => Add(inventory, id, quantity, null);

        // Leave the game's inventory loader intact. On Ruina's Mono runtime, transpiling
        // its foreach/finally can cause the freshly populated native list to be cleared.
        [HarmonyPatch(typeof(InventoryModel), nameof(InventoryModel.LoadFromSaveData))]
        private static class RestoreStock
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(ref SaveData data, out List<KeyValuePair<LorId, int>> __state)
            {
                __state = null;
                var cards = data?.GetData("cardList");
                if (cards == null || !CompositionStore.HasHistory) return;
                var ordinary = new SaveData(SaveDataType.List);
                foreach (var row in cards)
                {
                    var encoded = row?.GetData("id");
                    if (encoded?.GetDataType() == SaveDataType.Dictionary)
                    {
                        var id = LorId.LoadFromSaveData(encoded);
                        if (id.packageId == Entry.PackageId && CompositionStore.TryGetRegistered(id, out _))
                        {
                            if (__state == null) __state = new List<KeyValuePair<LorId, int>>();
                            __state.Add(new KeyValuePair<LorId, int>(id, row.GetInt("num")));
                            continue;
                        }
                    }
                    ordinary.AddToList(row);
                }
                if (__state == null) return;
                // Do not change the input snapshot. The same save may be loaded again.
                var input = new SaveData();
                foreach (var field in data.GetDictionarySelf())
                    input.AddData(field.Key, field.Key == "cardList" ? ordinary : field.Value);
                data = input;
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(InventoryModel __instance, List<KeyValuePair<LorId, int>> __state, bool __runOriginal)
            {
                if (__state == null || !__runOriginal) return;
                foreach (var saved in __state) Add(__instance, saved.Key, saved.Value, null);
            }
        }

        // Use the same grant path when a deck returns an owned copy.
        [HarmonyPatch]
        private static class ReturnDeckPage
        {
            private static IEnumerable<MethodBase> TargetMethods() => new MethodBase[]
            {
                AccessTools.Method(typeof(DeckModel), nameof(DeckModel.MoveCardToInventory)),
                AccessTools.Method(typeof(DeckModel), "AddCardForLoading")
            };

            [HarmonyPriority(Priority.Last)]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var add = AccessTools.Method(typeof(InventoryModel), nameof(InventoryModel.AddCard), new[] { typeof(LorId), typeof(int) });
                var guarded = AccessTools.Method(typeof(CreatedPageInventory), nameof(AddFromGame));
                var result = new List<CodeInstruction>(instructions);
                foreach (var instruction in result)
                    if (instruction.Calls(add))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = guarded;
                    }
                return result;
            }
        }
    }
}
