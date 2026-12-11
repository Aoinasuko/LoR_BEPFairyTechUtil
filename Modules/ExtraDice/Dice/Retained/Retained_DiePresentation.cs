using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal static class Retained_DiePresentation
    {
        private sealed class Palette
        {
            internal readonly Color Face, Glow;

            internal Palette(Color face, Color glow) { Face = face; Glow = glow; }
        }

        private static readonly Palette Green = new Palette(new Color32(96, 239, 103, 255), new Color32(167, 255, 168, 255));
        private static readonly Palette Purple = new Palette(new Color32(189, 111, 255, 255), new Color32(226, 176, 255, 255));
        private static readonly Palette Gray = new Palette(new Color32(183, 183, 183, 255), new Color32(225, 225, 225, 255));
        private static readonly Palette Gold = new Palette(new Color32(255, 202, 61, 255), new Color32(255, 237, 154, 255));

        private static Palette Colors(DiceBehaviour die)
        {
            if (Guaranteed_Die.IsGuaranteed(die)) return Gold;
            if (Linked_Die.IsLinked(die)) return Gray;
            if (Subtractive_Die.IsSubtractive(die)) return Purple;
            return Retained_Die.IsRetained(die) ? Green : null;
        }

        private sealed class IconTint
        {
            internal Color Original;
        }

        private static readonly ConditionalWeakTable<Image, IconTint> TintedIcons =
            new ConditionalWeakTable<Image, IconTint>();

        private static void SetIcon(Image icon, DiceBehaviour die)
        {
            if (icon == null) return;
            var palette = Colors(die);
            Guaranteed_Sparkles.Bind(icon, palette == Gold);
            if (palette != null)
            {
                var tint = TintedIcons.GetValue(icon, image => new IconTint { Original = image.color });
                Color color = palette.Face;
                if (palette != Green)
                {
                    // The native binder has just assigned this detail's original, colored sprite.
                    icon.sprite = Subtractive_IconMask.For(icon.sprite, preserveGlyph: palette == Gray || palette == Gold);
                }
                else
                {
                    var counterIcons = UISpriteDataManager.instance.CardStandbyBehaviourDetailIcons;
                    int detail = (int)die.Detail;
                    if (detail >= 0 && detail < counterIcons.Count) icon.sprite = counterIcons[detail];
                    color.g = 1f;
                }
                color.a = tint.Original.a;
                icon.color = color;
            }
            else if (TintedIcons.TryGetValue(icon, out var previous))
            {
                icon.color = previous.Original;
                TintedIcons.Remove(icon);
            }
        }

        private static void SetIcons(IList<Image> icons, List<DiceBehaviour> dice)
        {
            if (dice == null || icons == null) return;
            for (int i = 0; i < Math.Min(icons.Count, dice.Count); i++)
                SetIcon(icons[i], dice[i]);
        }

        private static void SetFaceColors(BattleSimpleActionUI_Dice slot, Palette palette)
        {
            slot.img_diceFace.color = slot.img_diceFaceClone.color = palette.Face;
            slot.img_diceFaceLinearDodge.color = slot.img_diceFaceLinearDodgeClone.color = palette.Glow;
        }

        [HarmonyPatch(typeof(BattleUnitKeepedDiceUI), nameof(BattleUnitKeepedDiceUI.Init))]
        private static class Patch_HeldDice
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var snapshot = AccessTools.Method(typeof(BattlePlayingCardDataInUnitModel),
                    nameof(BattlePlayingCardDataInUnitModel.GetDiceBehaviorList));
                var range = AccessTools.Method(typeof(BattleSimpleActionUI_Dice), nameof(BattleSimpleActionUI_Dice.SetRangeText),
                    new[] { typeof(DiceBehaviour) });
                return Transpilers.MethodReplacer(
                    Transpilers.MethodReplacer(instructions, snapshot, AccessTools.Method(typeof(Patch_HeldDice), nameof(VisibleDice))),
                    range, AccessTools.Method(typeof(Patch_HeldDice), nameof(SetRange)));
            }

            private static List<BattleDiceBehavior> VisibleDice(BattlePlayingCardDataInUnitModel keepCard)
            {
                // GetDiceBehaviorList already returns a snapshot of the native counter queue.
                var dice = keepCard.GetDiceBehaviorList();
                Retained_DieRuntime.AppendReserveForDisplay(keepCard.owner, dice);
                return dice;
            }

            private static void SetRange(BattleSimpleActionUI_Dice slot, DiceBehaviour die)
            {
                slot.SetRangeText(die);
                var palette = Colors(die);
                Guaranteed_Sparkles.Bind(slot.img_diceFace, palette == Gold);
                if (palette != null) SetFaceColors(slot, palette);
            }
        }

        [HarmonyPatch(typeof(UIOriginCardSlot), nameof(UIOriginCardSlot.SetData))]
        private static class Patch_LibraryPage
        {
            private static void Postfix(DiceCardItemModel cardmodel, Image[] ___img_BehaviourIcons) =>
                SetIcons(___img_BehaviourIcons, cardmodel?.GetBehaviourList());
        }

        [HarmonyPatch]
        private static class Patch_BattlePage
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetCard));
                yield return AccessTools.Method(typeof(BattleDiceCardUI), nameof(BattleDiceCardUI.SetEgoCardForPopup));
            }

            private static void Postfix(BattleDiceCardUI __instance) =>
                SetIcons(__instance.img_behaviourDetatilList, Coin_ActionPreview.DisplayDice(__instance.CardModel));
        }

        [HarmonyPatch]
        private static class Patch_DetailRow
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIDetailCardDescSlot), nameof(UIDetailCardDescSlot.SetBehaviourInfo));
                yield return AccessTools.Method(typeof(BattleDiceCard_BehaviourDescUI), nameof(BattleDiceCard_BehaviourDescUI.SetBehaviourInfo));
            }

            private static void Postfix(DiceBehaviour behaviour, Image ___img_detail, TMPro.TextMeshProUGUI ___txt_range)
            {
                SetIcon(___img_detail, behaviour);
                var palette = Colors(behaviour);
                if (___txt_range != null && palette != null) ___txt_range.color = palette.Face;
            }
        }

        [HarmonyPatch(typeof(BattleSimpleActionUI_Dice), nameof(BattleSimpleActionUI_Dice.SetRangeText),
            typeof(DiceBehaviour), typeof(int), typeof(int))]
        private static class Patch_RollRange
        {
            private static void Postfix(BattleSimpleActionUI_Dice __instance, DiceBehaviour behaviour)
            {
                var palette = Colors(behaviour);
                if (palette != null) __instance.txt_diceRange.color = palette.Face;
            }
        }

        [HarmonyPatch(typeof(BattleUnitDiceActionUI), nameof(BattleUnitDiceActionUI.SetAllDice))]
        private static class Patch_AreaRange
        {
            private static void Postfix(List<BattleDiceBehavior> behaviourList, List<BattleSimpleActionUI_Dice> ____remainDiceList,
                int ____firstDiceIdx)
            {
                // During mass attacks Ruina writes each visible die's range into the first slot.
                // Restore the first die's own range and tint after a mixed row.
                int visible = Math.Min(behaviourList.Count, ____remainDiceList.Count);
                if (____firstDiceIdx < 0 || ____firstDiceIdx >= visible - 1) return;
                var first = behaviourList[____firstDiceIdx].behaviourInCard;
                var last = behaviourList[visible - 1].behaviourInCard;
                if (Linked_Die.IsLinked(first) || Linked_Die.IsLinked(last) ||
                    Guaranteed_Die.IsGuaranteed(first) || Guaranteed_Die.IsGuaranteed(last))
                    ____remainDiceList[____firstDiceIdx].SetRangeText(first);
            }
        }

        [HarmonyPatch]
        private static class Patch_BattleDie
        {
            // The active die, queued dice and mass attacks use different bindings.
            private static IEnumerable<MethodBase> TargetMethods() =>
                AccessTools.GetDeclaredMethods(typeof(BattleSimpleActionUI_Dice))
                    .FindAll(method => method.Name == nameof(BattleSimpleActionUI_Dice.PrepareDice));

            private static void Postfix(BattleSimpleActionUI_Dice __instance, object __0, ref Color ___originColor,
                Image ___img_ActionDefeatDestoryed, Image ___img_ActionDefeatDestoryedLinear)
            {
                DiceBehaviour die;
                switch (__0)
                {
                    case BattleDiceBehavior b: die = b.behaviourInCard; break;
                    case BattleDiceBehaviourUI ui: die = ui.behaviourInCard; break;
                    case List<BattleCardBehaviourResult> log when log.Count > 0: die = log[0].behaviourRawData; break;
                    default: die = null; break;
                }
                var palette = Colors(die);
                Guaranteed_Sparkles.Bind(__instance.img_diceFace, palette == Gold);
                if (palette == null) return;
                SetFaceColors(__instance, palette);
                ___img_ActionDefeatDestoryed.color = palette.Face;
                ___img_ActionDefeatDestoryedLinear.color = palette.Glow;
                ___originColor = palette.Face;
                __instance.SetValueColor(BattleDiceValueColor.Normal);
            }
        }

        [HarmonyPatch]
        private static class Patch_FocusDie
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var signature = new[] { typeof(DiceBehaviour) };
                yield return AccessTools.Method(typeof(BattleFocusActionUI_Dice), "SetDicesColor", signature);
                yield return AccessTools.Method(typeof(BattleFocusActionUI_Dice), "SetDicesFinalColor", signature);
            }

            private static void Postfix(DiceBehaviour behaviour, Image ___img_diceFace, Image ___img_diceFaceSecond,
                Image ___img_diceLinearDodge, Image ___img_tensPlaces, Image ___img_unitsPlaces,
                Image ___img_diceFailFace, Image ___img_diceFailLinearDodge)
            {
                var palette = Colors(behaviour);
                Guaranteed_Sparkles.Bind(___img_diceFace, palette == Gold);
                if (palette == null) return;
                ___img_diceFace.color = ___img_diceFaceSecond.color = ___img_diceFailFace.color = palette.Face;
                ___img_tensPlaces.color = ___img_unitsPlaces.color = palette.Face;
                ___img_diceLinearDodge.color = ___img_diceFailLinearDodge.color = palette.Glow;
            }
        }
    }
}
