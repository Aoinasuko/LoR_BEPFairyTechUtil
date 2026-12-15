using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BEPFTU.Base;
using HarmonyLib;
using UI;
using UnityEngine;

namespace BEPFTU.CustomBattleSymbol
{
    internal sealed class ReceptionRewards
    {
        // StageModel and UnitBattleDataModel survive Act and floor changes. Neither
        // the pending flags nor references to battle units belong in a save file.
        private static readonly ConditionalWeakTable<StageModel, ReceptionRewards> Pending =
            new ConditionalWeakTable<StageModel, ReceptionRewards>();
        private readonly Dictionary<UnitBattleDataModel, Dictionary<LorId, bool>> requests =
            new Dictionary<UnitBattleDataModel, Dictionary<LorId, bool>>();
        private readonly Dictionary<UnitBattleDataModel, GrantScripts> checks =
            new Dictionary<UnitBattleDataModel, GrantScripts>();
        private bool? victory;

        private static bool Eligible(StageController controller, StageModel stage) =>
            stage?.ClassInfo != null && controller.stageType == StageType.Invitation && Persistence.Readable &&
            !ExplorationServices.Active && stage.ClassInfo.workshopID != SparringEquipment.StagePackage;

        private static bool Participating(StageModel stage, UnitBattleDataModel unit) =>
            unit?.unitData?.giftInventory != null && unit.enterTheBattle &&
            stage.floorList.Exists(f => f.GetUnitBattleDataList().Contains(unit)) && !unit.unitData.IsLockUnit();

        internal static GrantScripts ChecksFor(BattleUnitModel owner)
        {
            if (owner?.faction != Faction.Player || owner.UnitData == null) return null;
            var controller = Singleton<StageController>.Instance;
            var stage = controller?.GetStageModel();
            if (!Eligible(controller, stage) || controller.battleState != StageController.BattleState.Battle) return null;
            var rewards = Pending.GetOrCreateValue(stage);
            var unit = owner.UnitData;
            if (!rewards.checks.TryGetValue(unit, out var scripts))
            {
                if (!Participating(stage, unit)) return null;
                rewards.checks.Add(unit, scripts = new GrantScripts(rewards, unit));
            }
            return scripts;
        }

        internal bool IsQueued(UnitBattleDataModel unit, LorId id) =>
            requests.TryGetValue(unit, out var flags) && flags.ContainsKey(id);

        internal static bool Queue(StageController controller, UnitBattleDataModel unit, LorId id, bool requireVictory)
        {
            var stage = controller?.GetStageModel();
            if (!Eligible(controller, stage) || !BattleSymbols.IsRegistered(id) || !Participating(stage, unit) ||
                BattleSymbols.HasSymbol(unit.unitData, id)) return false;

            var rewards = Pending.GetOrCreateValue(stage);
            // OnStageClear can still award a symbol before native gift distribution.
            if (controller.battleState != StageController.BattleState.Battle && !rewards.victory.HasValue) return false;
            if (!rewards.requests.TryGetValue(unit, out var flags))
                rewards.requests.Add(unit, flags = new Dictionary<LorId, bool>());
            // Meeting an unconditional requirement supersedes a win-only request.
            if (flags.TryGetValue(id, out var existing) && (!existing || requireVictory)) return false;
            flags[id] = requireVictory;
            return true;
        }

        [HarmonyPatch(typeof(StageController), nameof(StageController.GameOver))]
        internal static class Finish
        {
            internal static void Prefix(StageController __instance, bool iswin, bool isbackbutton, out StageModel __state)
            {
                __state = __instance.GetStageModel();
                // The normal final Act sets battleState to None before GameOver.
                // Returning to the title calls GameOver(false) while still in battle.
                if (!isbackbutton && __instance.battleState == StageController.BattleState.None && Eligible(__instance, __state))
                    Pending.GetOrCreateValue(__state).victory = iswin;
            }

            internal static void Finalizer(StageModel __state)
            {
                if (__state != null) Pending.Remove(__state);
            }
        }

        // ApplyLibrarianGiftGain calls this once per actual participant on every used
        // floor, even on defeat, after checking locks and before the campaign save.
        [HarmonyPatch(typeof(UnitBattleDataModel), nameof(UnitBattleDataModel.AddGaindGifts))]
        private static class Distribute
        {
            private static void Postfix(UnitBattleDataModel __instance) =>
                Award(Singleton<StageController>.Instance.GetStageModel(), __instance);
        }

        internal static void Award(StageModel stage, UnitBattleDataModel unit)
        {
            if (stage == null || !Pending.TryGetValue(stage, out var rewards) || !rewards.victory.HasValue ||
                !unit.enterTheBattle) return;
            var stageId = stage.ClassInfo.id;
            rewards.requests.TryGetValue(unit, out var flags);
            foreach (var symbol in Catalog.All)
            {
                bool won = rewards.victory.Value;
                bool automatic = symbol.Rewards.TryGetValue(stageId, out bool needsWin) && (!needsWin || won);
                bool requested = flags != null && flags.TryGetValue(symbol.Id, out bool winOnly) && (!winOnly || won);
                if (!automatic && !requested) continue;
                var gift = BattleSymbols.Grant(unit.unitData, symbol.Id);
                if (gift != null) unit.gainGifts.Add(gift);
            }
        }

        // The native collection achievement counts distinct numeric IDs across the
        // whole library immediately after applying gifts. Only filter its local copy.
        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.CheckManyGifts))]
        internal static class CollectionCount
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
                instructions.MethodReplacer(AccessTools.Method(typeof(GiftInventory), nameof(GiftInventory.GetGifts)),
                    AccessTools.Method(typeof(CollectionCount), nameof(NativeGifts)));

            internal static List<GiftModel> NativeGifts(GiftInventory inventory)
            {
                var gifts = inventory.GetGifts();
                gifts.RemoveAll(gift => Catalog.Find(gift) != null);
                return gifts;
            }
        }

        // Vanilla allocates a fixed number of entries. Keep simultaneous vanilla
        // and mod rewards visible in the existing scrollable result panel.
        [HarmonyPatch(typeof(UIGiftInfoPanel), nameof(UIGiftInfoPanel.SetData))]
        private static class ResultSlots
        {
            private static void Prefix(IList<GiftModel> __0, List<UIGiftDataSlot> ___giftSlotList)
            {
                var slots = ___giftSlotList;
                if (slots == null || slots.Count == 0 || __0 == null || slots.Count >= __0.Count) return;
                for (int i = 0; i < __0.Count; i++)
                {
                    if (Catalog.Find(__0[i]) == null) continue;
                    var template = slots[slots.Count - 1];
                    while (slots.Count < __0.Count)
                    {
                        var copy = Object.Instantiate(template, template.transform.parent);
                        copy.Initialized();
                        slots.Add(copy);
                    }
                    break;
                }
            }
        }
    }
}
