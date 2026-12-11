using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BEPKeywordSet
{
    internal static class Instant_PageRestrictions
    {
        [HarmonyPatch]
        private static class Patch_PageAvailability
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleUnitModel), nameof(BattleUnitModel.CheckCardAvailable));
                yield return AccessTools.Method(typeof(BattleUnitModel), nameof(BattleUnitModel.CheckCardAvailableForPlayer));
            }

            private static void Postfix(BattleUnitModel __instance, BattleDiceCardModel card, ref bool __result)
            {
                if (!__result) return;
                var instant = Instant_Buff.Active(__instance);
                if (instant == null) return;
                int slot = instant.enemySlot >= 0 ? instant.enemySlot : __instance.cardOrder;
                if (Instant_Buff.Blocks(__instance, slot, card)) __result = false;
            }
        }

        [HarmonyPatch(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.PlayTurnAutoForEnemy))]
        private static class Patch_EnemySelection
        {
            private struct Instant_Selection
            {
                internal Instant_Buff buff;
                internal int previous;
            }

            private static void Prefix(BattleUnitModel ____self, int currentDiceSlotIdx,
                out Instant_Selection __state)
            {
                var buff = Instant_Buff.Active(____self);
                __state = new Instant_Selection { buff = buff, previous = buff?.enemySlot ?? -1 };
                if (buff != null) buff.enemySlot = currentDiceSlotIdx;
            }

            private static void Finalizer(Instant_Selection __state)
            {
                if (__state.buff != null) __state.buff.enemySlot = __state.previous;
            }
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnSelectCardAuto))]
        private static class Patch_EnemyReplacement
        {
            private static void Postfix(BattleUnitModel __instance, BattleDiceCardModel origin,
                int currentDiceSlotIdx, ref BattleDiceCardModel __result)
            {
                // Enemy passives may substitute a different page after the AI has built its legal hand.
                if (Instant_Buff.Blocks(__instance, currentDiceSlotIdx, __result))
                    __result = origin;
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.AddCard))]
        private static class Patch_AssignPage
        {
            private static bool Prefix(BattleUnitModel ____self, BattlePlayingCardSlotDetail __instance,
                BattleDiceCardModel card, bool isEnemyAuto)
            {
                var buff = Instant_Buff.Active(____self);
                if (buff == null || card == null) return true;
                if (!isEnemyAuto)
                    return !Instant_Buff.Blocks(____self, ____self.cardOrder, card);

                // PlayTurnAutoForEnemy has already checked the chosen card before moving it out of hand.
                if (buff.enemySlot >= 0 || ____self.speedDiceResult == null) return true;
                int available = __instance.cardAry.FindIndex(p => p == null);
                while (available >= 0 && available < __instance.cardAry.Count && available < ____self.speedDiceResult.Count &&
                    (____self.speedDiceResult[available].breaked || __instance.cardAry[available] != null))
                    available++;
                return !Instant_Buff.Blocks(____self, available, card);
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var findSlot = AccessTools.Method(typeof(List<BattlePlayingCardDataInUnitModel>), "FindIndex",
                    new[] { typeof(System.Predicate<BattlePlayingCardDataInUnitModel>) });
                foreach (var instruction in instructions)
                {
                    yield return instruction;
                    if (!instruction.Calls(findSlot)) continue;
                    // An empty restricted slot must not swallow the next normal slot's AI assignment.
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld,
                        AccessTools.Field(typeof(BattlePlayingCardSlotDetail), "_self"));
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Patch_AssignPage), nameof(EnemySlot)));
                }
            }

            private static int EnemySlot(int firstAvailable, BattleUnitModel owner)
            {
                var buff = Instant_Buff.Active(owner);
                return buff != null && buff.enemySlot >= 0 ? buff.enemySlot : firstAvailable;
            }
        }
    }
}
