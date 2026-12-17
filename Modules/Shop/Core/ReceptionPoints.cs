using System;
using System.Collections.Generic;
using BEPFTU.Base;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPLibraryShop
{
    // Stage storage lasts across Acts and changes of floor, but not across invitations.
    internal sealed class ReceptionPoints
    {
        private const string Key = Entry.PatchId + ".receptionPoints";
        private readonly HashSet<UnitBattleDataModel> defeated = new HashSet<UnitBattleDataModel>();
        private bool settled;
        private int notification;

        internal static long Value(int maxHp, int maxBreak, IEnumerable<DiceCardXmlInfo> deck)
        {
            long points = 3L * (Math.Max(0, maxHp) + (long)Math.Max(0, maxBreak));
            foreach (var page in deck)
                if (page != null && !page.isError)
                    points += ExplorationServices.PageSalePrice(page.Chapter, page.Rarity);
            return points;
        }

        private static bool Eligible(StageController controller, StageModel stage) =>
            stage?.ClassInfo != null && controller.stageType == StageType.Invitation &&
            !controller.IsEndContents && !ExplorationServices.Active &&
            stage.ClassInfo.workshopID != SparringEquipment.StagePackage &&
            !stage.GetStageStorageData<bool>(ModPaths.PackageId + ".raid", out _);

        // The game writes the final status of each participant before clearing the
        // battle objects. This also covers reinforcements absent from the wave XML.
        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.UpdateUnitData))]
        private static class RecordDefeat
        {
            private static void Postfix(BattleUnitModel __instance)
            {
                var unit = __instance.UnitData;
                if (__instance.faction != Faction.Enemy || !unit.enterTheBattle || !unit.isDead) return;
                var controller = Singleton<StageController>.Instance;
                var stage = controller.GetStageModel();
                if (!Eligible(controller, stage)) return;
                if (!stage.GetStageStorageData(Key, out ReceptionPoints rewards))
                    stage.SetStageStorgeData(Key, rewards = new ReceptionPoints());
                rewards.defeated.Add(unit);
            }
        }

        // Only the final victory executes WinStage. Defeat, abandonment and the
        // simulation, exploration and challenge result handlers skip it.
        [HarmonyPatch(typeof(StageModel), nameof(StageModel.WinStage))]
        private static class Victory
        {
            private static void Postfix(StageModel __instance)
            {
                if (!__instance.GetStageStorageData(Key, out ReceptionPoints rewards) || rewards.settled) return;
                rewards.settled = true;
                long total = 0;
                foreach (var unit in rewards.defeated)
                {
                    if (!unit.isDead) continue;
                    try
                    {
                        var data = unit.unitData;
                        total += Value(data.MaxHp, data.Break, data.GetDeck());
                    }
                    catch (Exception e)
                    {
                        // A broken guest definition must not interrupt the game's victory save.
                        Debug.LogWarning("[B.E.P LibraryShop] Could not price a defeated guest: " + e);
                    }
                }
                int credited = ShopEconomy.CreditReception(total);
                if (ShopSettings.NotifyReceptionPoints) rewards.notification = credited;
            }
        }

        internal static bool AppendNotification(bool show, List<string> lines)
        {
            var stage = Singleton<StageController>.Instance.GetStageModel();
            if (stage == null || !stage.GetStageStorageData(Key, out ReceptionPoints rewards) ||
                rewards.notification == 0) return show;
            lines.Add(ShopText.Get("PointsReceived", rewards.notification));
            rewards.notification = 0;
            return true;
        }
    }
}
