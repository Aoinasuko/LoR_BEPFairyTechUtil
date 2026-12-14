using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPKeywordSet
{
    // A single printed page can be played by several speed dice. Only a preview
    // opened for a specific action may use that action's temporary overrides.
    internal sealed class Coin_ActionPreview : MonoBehaviour
    {
        [ThreadStatic] internal static BattlePlayingCardDataInUnitModel Current;
        [ThreadStatic] private static BattlePlayingCardDataInUnitModel requested;
        private static readonly List<Coin_ActionPreview> Bound = new List<Coin_ActionPreview>();
        internal static bool HasViews => Bound.Count != 0;
        private BattlePlayingCardDataInUnitModel action;
        private BattleDiceCardUI view;
        private BattleDiceCardUI.Option[] options;

        internal static void Refresh(BattlePlayingCardDataInUnitModel page, bool includeHand = false)
        {
            if (Bound.Count != 0) RefreshBoundViews(page, includeHand);
        }

        private static void RefreshBoundViews(BattlePlayingCardDataInUnitModel page, bool includeHand)
        {
            var previous = requested;
            try
            {
                foreach (var binding in Bound.ToArray())
                {
                    if (!binding.view.isActiveAndEnabled || !ReferenceEquals(binding.view.CardModel, page.card)) continue;
                    if (binding.action != page && !(includeHand && binding.action == null)) continue;
                    requested = binding.action;
                    binding.view.SetCard(page.card, binding.options);
                }
            }
            finally { requested = previous; }
        }

        private void OnDestroy() => Bound.Remove(this);

        internal static List<DiceBehaviour> DisplayDice(DiceCardXmlInfo card, List<DiceBehaviour> printed)
        {
            if (Current?.card == null || !ReferenceEquals(Current.card.XmlData, card)) return printed;
            var display = printed;
            for (int i = 0; i < printed.Count; i++)
            {
                var die = Coin_PageOverrides.EffectiveDie(Current, i, printed[i]);
                die = DieChange_Presentation.Displayed(Current.card, i, die);
                if (ReferenceEquals(die, printed[i])) continue;
                if (ReferenceEquals(display, printed)) display = new List<DiceBehaviour>(printed);
                display[i] = die;
            }
            return display;
        }

        internal static List<DiceBehaviour> DisplayDice(BattleDiceCardModel model)
        {
            if (model == null) return null;
            var printed = model.GetBehaviourList();
            return ReferenceEquals(Current?.card, model) ? DisplayDice(model.XmlData, printed) : printed;
        }

        [HarmonyPatch]
        private static class Patch_ViewDice
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard));
                yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.ShowDetail));
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
                Transpilers.MethodReplacer(instructions, AccessTools.Method(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.GetBehaviourList)),
                    AccessTools.Method(typeof(Coin_ActionPreview), nameof(DisplayDice), new[] { typeof(BattleDiceCardModel) }));
        }

        [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard))]
        private static class Patch_Bind
        {
            private static void Prefix(BattleDiceCardModel cardModel, out BattlePlayingCardDataInUnitModel __state)
            {
                __state = Current;
                Current = ReferenceEquals(requested?.card, cardModel) ? requested : null;
            }

            private static void Postfix(BattleDiceCardUI __instance, BattleDiceCardModel cardModel, BattleDiceCardUI.Option[] options)
            {
                var binding = __instance.GetComponent<Coin_ActionPreview>();
                if (binding == null) binding = __instance.gameObject.AddComponent<Coin_ActionPreview>();
                if (binding.view == null)
                {
                    binding.view = __instance;
                    Bound.Add(binding);
                }
                binding.action = ReferenceEquals(Current?.card, cardModel) ? Current : null;
                binding.options = options;
            }

            private static void Finalizer(BattlePlayingCardDataInUnitModel __state) => Current = __state;
        }

        [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetEgoCardForPopup))]
        private static class Patch_PrintedEgo
        {
            private static void Prefix(BattleDiceCardUI __instance)
            {
                if (__instance.TryGetComponent<Coin_ActionPreview>(out var binding)) binding.action = null;
            }
        }

        private static readonly AccessTools.FieldRef<BattleFocusActionUI_Info, BattlePlayingCardDataInUnitModel> FocusAction =
            AccessTools.FieldRefAccess<BattleFocusActionUI_Info, BattlePlayingCardDataInUnitModel>("_playingCard");

        [HarmonyPatch]
        private static class Patch_ActionScope
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(PreviewDataUI), nameof(PreviewDataUI.SetCardData));
                yield return AccessTools.Method(typeof(BattleFocusActionUI_Info), "ResetCard");
                yield return AccessTools.Method(typeof(BattleUnitInformationUI), nameof(BattleUnitInformationUI.OpenUnitInformationByDice));
            }

            private static void Prefix(object __instance, object[] __args, out BattlePlayingCardDataInUnitModel __state)
            {
                __state = requested;
                if (__instance is PreviewDataUI) requested = (BattlePlayingCardDataInUnitModel)__args[0];
                else if (__instance is BattleFocusActionUI_Info focus) requested = FocusAction(focus);
                else
                {
                    var slots = ((BattleUnitModel)__args[0])?.cardSlotDetail?.cardAry;
                    int index = (int)__args[2];
                    requested = slots != null && index >= 0 && index < slots.Count ? slots[index] : null;
                }
            }

            private static void Finalizer(BattlePlayingCardDataInUnitModel __state) => requested = __state;
        }

        [HarmonyPatch(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.ShowDetail))]
        private static class Patch_Hover
        {
            private static void Prefix(BattleDiceCardUI __instance, out BattlePlayingCardDataInUnitModel __state)
            {
                __state = Current;
                Current = __instance.GetComponent<Coin_ActionPreview>()?.action;
            }
            private static void Finalizer(BattlePlayingCardDataInUnitModel __state) => Current = __state;
        }
    }
}
