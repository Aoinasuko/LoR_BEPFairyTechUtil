using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;
using TMPro;
using UI;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal static class Coin_Presentation
    {
        private static readonly ConditionalWeakTable<BattleCardBehaviourResult, Coin_Event> Results =
            new ConditionalWeakTable<BattleCardBehaviourResult, Coin_Event>();

        internal static string Signed(int value) => value.ToString("+0;-0;0", CultureInfo.InvariantCulture);

        // A numeric die can use the flip animation without rolling a coin. A coin
        // using another face still needs the delta, large values and resonance HUD.
        private static bool UsesFlip(DiceBehaviour die) =>
            DieDefinitions.CoinStyle(die) != null || Coin_Die.IsCoin(die);

        private static bool VisualOnly(DiceBehaviour die) =>
            DieDefinitions.CoinStyle(die) != null && !Coin_Die.IsCoin(die);

        internal static bool TryForRoll(object roll, out Coin_Event outcome)
        {
            if (roll is BattleCardBehaviourResult entry) return Results.TryGetValue(entry, out outcome);
            return Coin_Runtime.TryGetEvent(roll as BattleDiceBehavior, out outcome);
        }

        private static void SetRange(TextMeshProUGUI label, DiceBehaviour die)
        {
            if (label != null && Coin_Die.TryGet(die, out int power)) label.text = Signed(power);
        }

        [HarmonyPatch]
        private static class Patch_PageRange
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIDetailCardDescSlot), "SetText");
                yield return AccessTools.Method(typeof(BattleDiceCard_BehaviourDescUI), "SetText");
            }

            private static void Postfix(DiceBehaviour behaviour, TextMeshProUGUI ___txt_range) => SetRange(___txt_range, behaviour);
        }

        [HarmonyPatch(typeof(BattleSimpleActionUI_Dice), nameof(BattleSimpleActionUI_Dice.SetRangeText),
            typeof(DiceBehaviour), typeof(int), typeof(int))]
        private static class Patch_RollRange
        {
            private static void Postfix(BattleSimpleActionUI_Dice __instance, DiceBehaviour behaviour)
            {
                bool coin = Coin_Die.TryGet(behaviour, out int power);
                // A coin face replaces the range. Other styles keep the signed power visible.
                if (coin)
                    __instance.txt_diceRange.text = DieDefinitions.CoinStyle(behaviour) != null ? string.Empty : Signed(power);
                var flip = __instance.GetComponent<Coin_Flip>();
                if ((flip != null || coin || DieDefinitions.CoinStyle(behaviour) != null) &&
                    __instance.GetComponentInParent<BattleUnitKeepedDiceUI>() != null)
                    Preview(__instance, behaviour);
                // Area attacks rebind the native range while showing the rolled value.
                if (flip?.Roll != null && UsesFlip(behaviour))
                    __instance.txt_diceRange.enabled = false;
            }
        }

        [HarmonyPatch(typeof(BattleCardTotalResult), nameof(BattleCardTotalResult.SetResultDiceValue))]
        private static class Patch_RecordRoll
        {
            // Ruina resolves the whole exchange before animating it. A reused die can
            // already have a different face when the first result is played back.
            private static void Postfix(BattleCardTotalResult __instance, int value)
            {
                var entry = __instance.CurbehaviourResult;
                Results.Remove(entry);
                if (value >= 0 && Coin_Runtime.TryGetEvent(entry.behaviour, out var outcome)) Results.Add(entry, outcome);
            }
        }

        private static Coin_Flip Simple(BattleSimpleActionUI_Dice slot) =>
            Coin_Flip.Bind(slot, slot.img_diceFace, slot.txt_diceRange.font, slot.txt_diceRange, slot.layout_numbers, slot.layout_numberbgs,
                slot.img_diceFace, slot.img_diceFaceClone, slot.img_diceFaceLinearDodge, slot.img_diceFaceLinearDodgeClone, slot.imgDetailIcon_Center);

        internal static void Preview(BattleSimpleActionUI_Dice slot, DiceBehaviour die)
        {
            if (UsesFlip(die)) Simple(slot).Preview(die);
            else slot.GetComponent<Coin_Flip>()?.ResetSlot();
        }

        [HarmonyPatch]
        private static class Patch_BindSlot
        {
            private static IEnumerable<MethodBase> TargetMethods() => AccessTools.GetDeclaredMethods(typeof(BattleSimpleActionUI_Dice))
                .FindAll(m => m.Name == nameof(BattleSimpleActionUI_Dice.PrepareDice));

            private static void Postfix(BattleSimpleActionUI_Dice __instance, object __0)
            {
                if (__0 is List<BattleCardBehaviourResult> log && log.Count != 0)
                {
                    if (Results.TryGetValue(log[0], out _) || VisualOnly(log[0].behaviourRawData))
                        Simple(__instance).Begin(log[0]);
                    else Preview(__instance, log[0].behaviourRawData);
                }
                else if (__0 is BattleDiceBehavior live)
                    Preview(__instance, DieChange_Presentation.Displayed(live.card?.card, live.Index, live.behaviourInCard));
                else if (__0 is BattleDiceBehaviourUI queued)
                    Preview(__instance, DieChange_Presentation.Displayed(queued.cardmodel, queued.Index, queued.behaviourInCard));
                else __instance.GetComponent<Coin_Flip>()?.ResetSlot();
            }
        }

        [HarmonyPatch(typeof(BattleUnitDiceActionUI), nameof(BattleUnitDiceActionUI.RollRoulette))]
        private static class Patch_Roulette
        {
            private static void Postfix(List<BattleSimpleActionUI_Dice> ____remainDiceList, RawImage ____rouletteImage, int ____firstDiceIdx)
            {
                if (____firstDiceIdx >= 0 && ____firstDiceIdx < ____remainDiceList.Count)
                    ____remainDiceList[____firstDiceIdx].GetComponent<Coin_Flip>()?.HideRoulette(____rouletteImage);
            }
        }

        [HarmonyPatch]
        private static class Patch_ShowResult
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleUnitDiceActionUI), nameof(BattleUnitDiceActionUI.SetDice));
                yield return AccessTools.Method(typeof(BattleUnitDiceActionUI), nameof(BattleUnitDiceActionUI.SetDiceNew));
            }

            private static void Postfix(BattleUnitDiceActionUI __instance, bool isResultDice)
            {
                if (!isResultDice || __instance.currentDice == null) return;
                var flip = __instance.currentDice.GetComponent<Coin_Flip>();
                if (flip != null && flip.IsRolling && flip.Roll is BattleCardBehaviourResult entry)
                {
                    Results.TryGetValue(entry, out var result);
                    flip.ShowOutcome(result);
                }
            }
        }

        [HarmonyPatch(typeof(BattleSimpleActionUI_Dice), nameof(BattleSimpleActionUI_Dice.SetDiceValue))]
        private static class Patch_RollValue
        {
            private static void Prefix(BattleSimpleActionUI_Dice __instance, bool enable, ref int diceValue,
                out int __state)
            {
                __state = 0;
                if (enable && __instance.TryGetComponent<Coin_Flip>(out var flip) && flip.Roll != null)
                {
                    diceValue = Math.Max(0, flip.StageValue(diceValue));
                    if (diceValue > 999) __state = diceValue;
                    else flip.HideLargeValue();
                }
            }

            private static void Postfix(BattleSimpleActionUI_Dice __instance, int __state)
            {
                if (__state == 0) return;
                // The three native sprites only cover 0..999.
                __instance.OffDiceValue();
                __instance.GetComponent<Coin_Flip>().ShowLargeValue(__state);
            }
        }

        private static void ShowLive(Coin_Flip flip, BattleDiceBehavior die)
        {
            if (flip == null || !ReferenceEquals(flip.Roll, die)) return;
            Coin_Runtime.TryGetEvent(die, out var outcome);
            flip.ShowOutcome(outcome);
        }

        internal static readonly AccessTools.FieldRef<BattleUnitDiceActionUI, List<BattleSimpleActionUI_Dice>> Slots =
            AccessTools.FieldRefAccess<BattleUnitDiceActionUI, List<BattleSimpleActionUI_Dice>>("_remainDiceList");

        private static void StartArea(BattlePlayingCardDataInUnitModel card, bool all)
        {
            var ui = card?.owner?.view?.diceActionUI;
            if (ui == null) return;
            var dice = card.GetDiceBehaviorList();
            var slots = Slots(ui);
            int count = Math.Min(slots.Count, all ? dice.Count : Math.Min(1, dice.Count));
            for (int i = 0; i < count; i++)
            {
                var slot = slots[i];
                if (Coin_Runtime.TryGetEvent(dice[i], out var outcome) || VisualOnly(dice[i].behaviourInCard))
                {
                    var flip = Simple(slot);
                    if (outcome != null && ReferenceEquals(flip.ShownEvent, outcome)) continue;
                    flip.ResetSlot();
                    flip.Begin(dice[i]);
                }
                else Preview(slot, dice[i].behaviourInCard);
            }
        }

        [HarmonyPatch(typeof(BattleFarAreaPlayManager), "RollDicePhase")]
        private static class Patch_AreaRoll
        {
            private static void Prefix(float ____elapsed, out bool __state) => __state = ____elapsed < UnityEngine.Mathf.Epsilon;

            private static void Postfix(BattleFarAreaPlayManager __instance, bool __state)
            {
                var attack = __instance.attacker.currentDiceAction;
                if (!__state || attack?.currentBehavior == null) return;
                StartArea(attack, false);
                bool summation = attack.card.GetSpec().Ranged == CardRange.FarArea;
                foreach (var victim in __instance.victims) StartArea(victim.playingCard, summation);
            }
        }

        [HarmonyPatch(typeof(BattleUnitDiceActionUI), nameof(BattleUnitDiceActionUI.SetAllDice))]
        private static class Patch_AreaResult
        {
            private static void Postfix(List<BattleDiceBehavior> behaviourList, List<BattleSimpleActionUI_Dice> ____remainDiceList)
            {
                if (behaviourList == null || !behaviourList.Exists(die => UsesFlip(die.behaviourInCard))) return;
                for (int i = 0; i < Math.Min(behaviourList.Count, ____remainDiceList.Count); i++)
                {
                    var slot = ____remainDiceList[i];
                    // SetAllDice repeatedly writes slot zero's range while displaying the rest.
                    var die = behaviourList[i].behaviourInCard;
                    if (i == 0 || UsesFlip(die)) slot.SetRangeText(die);
                    if (!Coin_Runtime.TryGetEvent(behaviourList[i], out var outcome) && !VisualOnly(die))
                    {
                        if (Coin_Die.IsCoin(die)) slot.OffDiceValue();
                        continue;
                    }
                    var flip = Simple(slot);
                    if (outcome != null && ReferenceEquals(flip.ShownEvent, outcome)) continue;
                    if (flip.ShownEvent != null) flip.ResetSlot();
                    flip.Begin(behaviourList[i]);
                    flip.ShowOutcome(outcome);
                }
            }
        }

        private static readonly AccessTools.FieldRef<BattleFocusActionUI_Dice, Image> FocusFace = FocusImage("img_diceFace");
        private static readonly AccessTools.FieldRef<BattleFocusActionUI_Dice, Image> FocusSecond = FocusImage("img_diceFaceSecond");
        private static readonly AccessTools.FieldRef<BattleFocusActionUI_Dice, Image> FocusGlow = FocusImage("img_diceLinearDodge");
        private static readonly AccessTools.FieldRef<BattleFocusActionUI_Dice, Image> FocusIcon = FocusImage("img_diceActionDetail");
        private static readonly AccessTools.FieldRef<BattleFocusActionUI_Dice, Image> FocusTens = FocusImage("img_tensPlaces");
        private static readonly AccessTools.FieldRef<BattleFocusActionUI_Dice, Image> FocusUnits = FocusImage("img_unitsPlaces");
        private static readonly AccessTools.FieldRef<BattleFocusActionUI_Info, BattlePlayingCardDataInUnitModel> FocusCard =
            AccessTools.FieldRefAccess<BattleFocusActionUI_Info, BattlePlayingCardDataInUnitModel>("_playingCard");
        private static AccessTools.FieldRef<BattleFocusActionUI_Dice, Image> FocusImage(string field) =>
            AccessTools.FieldRefAccess<BattleFocusActionUI_Dice, Image>(field);

        private static Coin_Flip Focus(BattleFocusActionUI_Dice slot)
        {
            var info = slot.GetComponentInParent<BattleFocusActionUI_Info>();
            var face = FocusFace(slot);
            return Coin_Flip.Bind(slot, face, info?.txt_curDiceAbility?.font, null, FocusTens(slot).transform, FocusUnits(slot).transform,
                face, FocusSecond(slot), FocusGlow(slot), FocusIcon(slot));
        }

        [HarmonyPatch(typeof(BattleFocusActionUI_Dice), nameof(BattleFocusActionUI_Dice.PrepareDiceUI))]
        private static class Patch_FocusPreview
        {
            private static void Postfix(BattleFocusActionUI_Dice __instance, BattleDiceBehavior diceBehaviour)
            {
                var flip = __instance.GetComponent<Coin_Flip>();
                if (flip != null && ReferenceEquals(flip.Roll, diceBehaviour)) return;
                if (UsesFlip(diceBehaviour?.behaviourInCard)) Focus(__instance).Preview(diceBehaviour.behaviourInCard);
                else flip?.ResetSlot();
            }
        }

        [HarmonyPatch]
        private static class Patch_FocusValue
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleFocusActionUI_Dice), nameof(BattleFocusActionUI_Dice.SetVanillaValue));
                yield return AccessTools.Method(typeof(BattleFocusActionUI_Dice), nameof(BattleFocusActionUI_Dice.SetFinalValue));
            }

            private static void Prefix(BattleFocusActionUI_Dice __instance, ref int value, out int __state)
            {
                __state = 0;
                if (__instance.TryGetComponent<Coin_Flip>(out var flip)) value = flip.StageValue(value);
                if (value >= 0 && value < 100) return;
                var info = __instance.GetComponentInParent<BattleFocusActionUI_Info>();
                if (info == null || !Coin_Die.IsCoin(FocusCard(info)?.currentBehavior?.behaviourInCard)) return;
                // The native focus slot indexes two single-digit sprites without bounds checks.
                __state = value;
                value = UnityEngine.Mathf.Clamp(value, 0, 99);
            }

            private static void Postfix(BattleFocusActionUI_Dice __instance, int __state, Image ___img_tensPlaces, Image ___img_unitsPlaces)
            {
                var flip = __instance.GetComponent<Coin_Flip>();
                if (__state > 99 && flip != null)
                {
                    ___img_tensPlaces.enabled = ___img_unitsPlaces.enabled = false;
                    flip.ShowLargeValue(__state);
                }
                else flip?.HideLargeValue();
            }
        }

        [HarmonyPatch(typeof(BattleFocusActionUI_Info), nameof(BattleFocusActionUI_Info.EndAppearAnimation))]
        private static class Patch_FocusRoll
        {
            private static void Postfix(BattleFocusActionUI_Info __instance, BattlePlayingCardDataInUnitModel ____playingCard)
            {
                var slot = __instance.curDice;
                if (slot == null) return;
                slot.GetComponent<Coin_Flip>()?.ResetSlot();
                var die = ____playingCard?.currentBehavior;
                if (!UsesFlip(die?.behaviourInCard)) return;
                var flip = Focus(slot);
                flip.Begin(die);
                flip.HideRoulette(__instance.rollingImage);
            }
        }

        [HarmonyPatch(typeof(BattleFocusActionUI_Info), nameof(BattleFocusActionUI_Info.DuringActionAnimation))]
        private static class Patch_FocusResult
        {
            private static void Postfix(BattleFocusActionUI_Info __instance, BattlePlayingCardDataInUnitModel ____playingCard) =>
                ShowLive(__instance.curDice.GetComponent<Coin_Flip>(), ____playingCard?.currentBehavior);
        }
    }
}
