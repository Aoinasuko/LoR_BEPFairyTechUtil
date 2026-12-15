using System.Collections.Generic;
using System.Reflection;
using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class Evolution_Presentation
    {
        // Definitions and IDs are shared by many cards. Only these particular arrivals
        // receive a reveal, even if their librarian opens their hand in a later Scene.
        private static readonly Dictionary<BattleUnitModel, Dictionary<BattleDiceCardModel, BattleDiceCardModel>> Pending =
            new Dictionary<BattleUnitModel, Dictionary<BattleDiceCardModel, BattleDiceCardModel>>();

        internal static void Mark(BattleDiceCardModel evolved, BattleDiceCardModel original)
        {
            var owner = evolved?.owner;
            if (owner == null || owner.faction != Faction.Player || original == null || ReferenceEquals(evolved, original)) return;
            if (!Pending.TryGetValue(owner, out var hand)) Pending.Add(owner, hand = new Dictionary<BattleDiceCardModel, BattleDiceCardModel>());
            hand.Remove(original);
            hand[evolved] = original;
        }

        internal static bool IsHandVisible(BattleUnitCardsInHandUI hand, BattleUnitModel owner)
        {
            if (owner == null || owner.faction != Faction.Player || hand == null || !hand.isActiveAndEnabled ||
                hand.rootobj == null || !hand.rootobj.activeInHierarchy ||
                hand.CurrentHandState != BattleUnitCardsInHandUI.HandState.BattleCard ||
                (hand.SelectedModel ?? hand.HOveredModel) != owner) return false;
            var manager = SingletonBehavior<BattleManagerUI>.Instance;
            return manager != null && manager.ui_unitCardsInHand == hand &&
                Singleton<StageController>.Instance.battleState == StageController.BattleState.Battle;
        }

        [HarmonyPatch]
        private static class Patch_ObserveHand
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattleUnitCardsInHandUI), nameof(BattleUnitCardsInHandUI.UpdateCardList));
                // Slots may be bound while their canvas is disabled or while they are
                // sliding in from off-screen. Wait for the visible native hand in that case.
                yield return AccessTools.DeclaredMethod(typeof(BattleUnitCardsInHandUI), "Update");
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleUnitCardsInHandUI __instance)
            {
                if (Pending.Count == 0) return;
                var owner = __instance.SelectedModel ?? __instance.HOveredModel;
                if (owner == null || !Pending.TryGetValue(owner, out var arrivals) || !IsHandVisible(__instance, owner)) return;
                var slots = __instance.GetCardUIList();
                if (slots == null) return;
                foreach (var slot in slots)
                {
                    var target = slot != null ? slot.CardModel : null;
                    if (target == null || !arrivals.TryGetValue(target, out var original) ||
                        !slot.isActiveAndEnabled || !DeckExtension.Hand(owner.allyCardDetail).Contains(target)) continue;
                    if (!Evolution_Effect.IsOnScreen(slot) || Incineration_EffectSlot.IsHidden(slot)) continue;
                    // Consume before the native renderer is asked to draw the old face.
                    // A synchronous UI rebuild must not start the same reveal a second time.
                    arrivals.Remove(target);
                    if (arrivals.Count == 0) Pending.Remove(owner);
                    Evolution_Effect.Play(__instance, slot, owner, target, original);
                }
            }
        }

        [HarmonyPatch]
        private static class Patch_CardInteraction
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.OnPdSubmit));
                yield return AccessTools.DeclaredMethod(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.OnClick));
            }

            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleDiceCardUI __instance) => Evolution_Effect.FinishOn(__instance);
        }

        [HarmonyPatch(typeof(Incineration_Runtime), nameof(Incineration_Runtime.TryStart))]
        private static class Patch_BurningEvolvedPage
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(BattleDiceCardUI view) => Evolution_Effect.FinishOn(view);
        }

        [HarmonyPatch]
        private static class Patch_BattleEnd
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.DeclaredMethod(typeof(StageController), "InitCommon");
                yield return AccessTools.DeclaredMethod(typeof(StageController), nameof(StageController.ClearBattle));
                yield return AccessTools.DeclaredMethod(typeof(StageController), nameof(StageController.EndBattle));
            }
            private static void Prefix() => Pending.Clear();
        }
    }
}
