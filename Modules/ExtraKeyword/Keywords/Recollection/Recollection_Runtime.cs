using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace BEPKeywordSet
{
    public static class Recollection_Runtime
    {
        public static Recollection_Buff Get(BattleUnitModel unit) =>
            unit?.bufListDetail?.GetActivatedBufList().Find(buf => buf is Recollection_Buff && !buf.IsDestroyed()) as Recollection_Buff;

        public static void Wait(BattleUnitModel unit, BattleDiceCardModel page, int wait)
        {
            if (unit?.bufListDetail == null || unit.allyCardDetail == null || page == null ||
                (page.owner != null && page.owner != unit)) return;
            var buff = Get(unit);
            bool alreadyWaiting = buff?.Waiting.ContainsKey(page) == true;
            if (buff == null)
            {
                buff = new Recollection_Buff();
                buff.SetWait(page, wait);
                unit.bufListDetail.AddBuf(buff);
                if (Get(unit) != buff) return;
            }
            else buff.SetWait(page, wait);
            // A temporary copy keeps its temporary lifetime on return, but can wait across Scenes.
            page.exhaust = false;
            // A source hand's OnPageMoved can inspect or change the countdown immediately.
            if (!alreadyWaiting) BattleFeatureHooks.StoreWaiting(unit, page);
        }

        internal static void Start(BattleUnitModel unit, BattleDiceCardModel page, int wait)
        {
            // Multiple child abilities can call their base for one use of a generated face.
            // A later child must preserve any changes the earlier effects made to its countdown.
            if (Page_Keywords.IsGenerated(page.GetID()) && Get(unit)?.Waiting.ContainsKey(page) == true) return;
            long turns = wait;
            foreach (var passive in unit.passiveDetail.PassiveList)
                if (passive.isActiavted && passive is Recollection_IWaitModifier modifier)
                    turns += modifier.AdditionalRecollectionWait(page);
            Wait(unit, page, (int)Math.Max(1L, Math.Min(int.MaxValue, turns)));
        }

        // The actual piles (the game's GetDeck and GetHand methods return snapshots).
        public static void RemoveFromSourcePiles(BattleAllyCardDetail cards, BattleDiceCardModel page)
            => BattleFeatureHooks.RemoveFromSourcePiles(cards, page);

        // Explicit Single-use still applies when a conditional page script elects to
        // consume its copy. A copy which actually entered Reminiscence is already stored.
        [HarmonyPatch(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.IsExhaustOnUse))]
        private static class Patch_WaitingCopy
        {
            private static void Postfix(BattleDiceCardModel __instance, ref bool __result)
            {
                if (__result && Keyword_Utilities.TryGetRecollectionRemaining(__instance.owner, __instance, out _))
                    __result = false;
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardDataInUnitModel), nameof(BattlePlayingCardDataInUnitModel.OnUseCard))]
        private static class Patch_OnPlay
        {
            private static void Postfix(BattlePlayingCardDataInUnitModel __instance, bool __runOriginal)
            {
                if (__runOriginal && !__instance.isKeepedCard && __instance.card != null && !Page_Keywords.HandlesRecollection(__instance.cardAbility)
                    && Page_Keywords.TryGetRecollectionWait(__instance.card.GetID(), out int wait))
                    Start(__instance.owner, __instance.card, wait);
            }
        }

        // Instant pages have no playing slot. Register their XML effect after the native
        // OnUseInstance callback, before the game can exhaust a page or its personal E.G.O.
        [HarmonyPatch(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.AddCard))]
        private static class Patch_OnInstant
        {
            private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardSelfAbilityBase> Script =
                AccessTools.FieldRefAccess<BattleDiceCardModel, DiceCardSelfAbilityBase>("_script");

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var check = AccessTools.Method(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.IsExhaustOnUse));
                var owner = AccessTools.Field(typeof(BattlePlayingCardSlotDetail), "_self");
                var resolve = AccessTools.Method(typeof(Patch_OnInstant), nameof(Resolve));
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(check))
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
                        yield return new CodeInstruction(OpCodes.Ldfld, owner);
                        yield return new CodeInstruction(OpCodes.Call, resolve);
                    }
                    else yield return instruction;
                }
            }

            private static bool Resolve(BattleDiceCardModel card, BattleUnitModel unit)
            {
                if (!Page_Keywords.HandlesRecollection(Script(card))
                    && Page_Keywords.TryGetRecollectionWait(card.GetID(), out int wait))
                    Start(unit, card, wait);
                return card.IsExhaustOnUse();
            }
        }
    }
}
