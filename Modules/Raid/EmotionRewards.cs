using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BEPRaidBattle
{
    // Only the two lookups inside the native reward generators see this floor.
    // The actual stage, recipients, selected-card history and shared E.G.O. hand stay on the main team.
    internal static class EmotionRewardSource
    {
        [ThreadStatic] private static SephirahType source;

        internal static readonly MethodInfo Abnormalities =
            AccessTools.Method(typeof(StageLibraryFloorModel), "CreateSelectableList");
        internal static readonly MethodInfo Egos =
            AccessTools.Method(typeof(StageLibraryFloorModel), "CreateSelectableEgoList");

        internal static T Draw<T>(SephirahType floor, Func<T> draw)
        {
            SephirahType previous = source;
            source = floor;
            try { return draw(); }
            finally { source = previous; }
        }

        [HarmonyPatch(typeof(EmotionCardXmlList), nameof(EmotionCardXmlList.GetDataList),
            typeof(SephirahType), typeof(int), typeof(int))]
        private static class AbnormalityPool
        {
            private static void Prefix(ref SephirahType sephirah, ref int floorLevel)
            {
                if (source == SephirahType.None) return;
                sephirah = source;
                floorLevel = FloorLevel(source);
            }
        }

        [HarmonyPatch(typeof(EmotionEgoXmlList), nameof(EmotionEgoXmlList.GetDataList))]
        private static class EgoPool
        {
            private static void Prefix(ref SephirahType sephirah)
            {
                if (source != SephirahType.None) sephirah = source;
            }
        }

        internal static int FloorLevel(SephirahType floor)
        {
            var libraryFloor = LibraryModel.Instance.GetFloor(floor);
            if (libraryFloor == null) return 0;
            return Singleton<StageController>.Instance.IsRebattle ? libraryFloor.TemporaryLevel : libraryFloor.Level;
        }

        internal static bool HasEgo(SephirahType floor) => FloorLevel(floor) >= 6;

        internal static bool IsMainTeam(EmotionBattleTeamModel team)
        {
            return RaidBattle.Active && RaidBattle.Locked && team.faction == Faction.Player && team.sep == RaidBattle.Main;
        }
    }

    [HarmonyPatch(typeof(StageLibraryFloorModel), nameof(StageLibraryFloorModel.StartPickEmotionCard))]
    internal static class EmotionRewardOffers
    {
        private static readonly Func<StageLibraryFloorModel, int, List<EmotionCardXmlInfo>> DrawAbnormalities =
            (Func<StageLibraryFloorModel, int, List<EmotionCardXmlInfo>>)Delegate.CreateDelegate(
                typeof(Func<StageLibraryFloorModel, int, List<EmotionCardXmlInfo>>), EmotionRewardSource.Abnormalities);
        private static readonly Func<StageLibraryFloorModel, List<EmotionEgoXmlInfo>> DrawEgos =
            (Func<StageLibraryFloorModel, List<EmotionEgoXmlInfo>>)Delegate.CreateDelegate(
                typeof(Func<StageLibraryFloorModel, List<EmotionEgoXmlInfo>>), EmotionRewardSource.Egos);

        private static List<EmotionCardXmlInfo> Abnormalities(StageLibraryFloorModel floor, int level)
        {
            if (!EmotionRewardSource.IsMainTeam(floor.team)) return DrawAbnormalities(floor, level);
            var offer = EmotionOffer<EmotionCardXmlInfo>.Open(floor, RaidBattle.PerFloorRewards(false), level,
                () => DrawAbnormalities(floor, level),
                () => EmotionRewardSource.Draw(RaidBattle.Sub, () => DrawAbnormalities(floor, level)));
            EmotionSwitchView.For(SingletonBehavior<BattleManagerUI>.Instance.ui_levelup).Prepare(offer);
            return offer.Current;
        }

        private static List<EmotionEgoXmlInfo> Egos(StageLibraryFloorModel floor)
        {
            if (!EmotionRewardSource.IsMainTeam(floor.team)) return DrawEgos(floor);
            int level = floor.team.emotionLevel - floor.team.egoSelectionPoint + 1;
            var offer = EmotionOffer<EmotionEgoXmlInfo>.Open(floor, RaidBattle.PerFloorRewards(true), level,
                () => EmotionRewardSource.HasEgo(RaidBattle.Main) ? DrawEgos(floor) : new List<EmotionEgoXmlInfo>(),
                () => EmotionRewardSource.HasEgo(RaidBattle.Sub)
                    ? EmotionRewardSource.Draw(RaidBattle.Sub, () => DrawEgos(floor))
                    : new List<EmotionEgoXmlInfo>());
            EmotionSwitchView.For(SingletonBehavior<BattleManagerUI>.Instance.ui_levelup).Prepare(offer);
            return offer.Current;
        }

        // Keep the game's ordering, empty-pool handling, and level/point accounting intact.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var abnormalities = AccessTools.Method(typeof(EmotionRewardOffers), nameof(Abnormalities));
            var egos = AccessTools.Method(typeof(EmotionRewardOffers), nameof(Egos));
            foreach (var instruction in instructions)
            {
                if (Equals(instruction.operand, EmotionRewardSource.Abnormalities))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = abnormalities;
                }
                else if (Equals(instruction.operand, EmotionRewardSource.Egos))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = egos;
                }
                yield return instruction;
            }
        }
    }

    [HarmonyPatch(typeof(EmotionBattleTeamModel), nameof(EmotionBattleTeamModel.UpdateCoin))]
    internal static class EmotionSubFloorEgoPoints
    {
        private static void Prefix(EmotionBattleTeamModel __instance, out int __state)
        {
            __state = __instance.emotionLevel;
        }

        private static void Postfix(EmotionBattleTeamModel __instance, int __state)
        {
            int earned = __instance.emotionLevel - Math.Max(__state, 2);
            if (earned > 0 && EmotionRewardSource.IsMainTeam(__instance) &&
                !EmotionRewardSource.HasEgo(RaidBattle.Main) && EmotionRewardSource.HasEgo(RaidBattle.Sub))
                __instance.egoSelectionPoint += earned;
        }
    }

    [HarmonyPatch(typeof(EmotionBattleTeamModel), nameof(EmotionBattleTeamModel.CanUsingEgo))]
    internal static class EmotionSubFloorEgoCooldown
    {
        private static void Postfix(EmotionBattleTeamModel __instance, ref bool __result)
        {
            if (__result || !RaidBattle.Active || !RaidBattle.Locked || __instance.faction != Faction.Player) return;
            // CreateEmotionCoin asks the unit's home team. Both crews charge the same hand.
            if (__instance.sep == RaidBattle.Sub)
                __result = Singleton<StageController>.Instance.GetCurrentStageFloorModel().team.CanUsingEgo();
            else if (__instance.sep == RaidBattle.Main && __instance.emotionLevel >= 3)
                __result = EmotionRewardSource.HasEgo(RaidBattle.Sub);
        }
    }

    [HarmonyPatch(typeof(BattleUnitEmotionDetail), nameof(BattleUnitEmotionDetail.Reset))]
    internal static class EmotionSubFloorLimit
    {
        private static void Postfix(BattleUnitEmotionDetail __instance, BattleUnitModel ____self)
        {
            if (!RaidBattle.Active || !RaidBattle.Locked || ____self.faction != Faction.Player ||
                ____self.UnitData.unitData.OwnerSephirah != RaidBattle.Sub) return;
            var floor = RaidBattle.Sub;
            int cap = floor == SephirahType.Binah || floor == SephirahType.Hokma ? 5 :
                Math.Min(EmotionRewardSource.FloorLevel(floor), 5);
            __instance.SetMaxEmotionLevel(cap);
        }
    }

    [HarmonyPatch(typeof(BattleUnitCardsInHandUI), "SetEgoToggleState")]
    internal static class EmotionSharedHand
    {
        private static void Prefix(ref BattleUnitCardsInHandUI.EgoToggleState state, BattleUnitModel ____selectedUnit,
            BattleUnitModel ____hOveredUnit, UnityEngine.UI.Toggle ___toggle_ShowEgo)
        {
            if (state != BattleUnitCardsInHandUI.EgoToggleState.Hide || !RaidBattle.Active || !RaidBattle.Locked) return;
            var unit = ____selectedUnit ?? ____hOveredUnit;
            if (unit == null || unit.faction != Faction.Player || unit.Book.GetBookClassInfoId() == 250022 ||
                !Singleton<SpecialCardListModel>.Instance.ExistEgoCardBySelected()) return;
            state = ___toggle_ShowEgo.isOn ? BattleUnitCardsInHandUI.EgoToggleState.On : BattleUnitCardsInHandUI.EgoToggleState.Off;
        }
    }
}
