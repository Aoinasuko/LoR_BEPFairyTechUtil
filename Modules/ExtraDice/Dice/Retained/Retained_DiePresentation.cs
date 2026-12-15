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
        // Coins have their own textured face. A second, non-coin style can
        // still decorate the same slot when multiple effects are present.
        private static DieStyle FaceStyle(DiceBehaviour die)
        {
            var style = DieDefinitions.Style(die);
            return style?.Animation == DieAnimation.Coin ? null : style;
        }

        private sealed class VoidGlyph
        {
            internal Color Original;
            internal Sprite NativeGlyph, Mask;
        }

        private static readonly ConditionalWeakTable<Image, VoidGlyph> VoidGlyphs =
            new ConditionalWeakTable<Image, VoidGlyph>();

        private static void SetIcon(Image icon, DiceBehaviour die, Graphic range = null)
        {
            if (icon == null) return;
            var style = FaceStyle(die);
            Guaranteed_Sparkles.Bind(icon, style?.Animation == DieAnimation.Sparkles);
            var tint = icon.GetComponent<PageDieTint>();
            if (style != null)
            {
                if (style.Animation != DieAnimation.Retained)
                {
                    // The native binder has just assigned this detail's original, colored sprite.
                    icon.sprite = Subtractive_IconMask.For(icon.sprite, preserveGlyph: style.Animation != DieAnimation.Subtractive);
                }
                else
                {
                    var counterIcons = UISpriteDataManager.instance.CardStandbyBehaviourDetailIcons;
                    int detail = (int)die.Detail;
                    if (detail >= 0 && detail < counterIcons.Count) icon.sprite = counterIcons[detail];
                }
                if (tint == null) tint = icon.gameObject.AddComponent<PageDieTint>();
                tint.Apply(icon, style.IconColor);
            }
            else if (tint != null) tint.Restore(icon);
            Void_Fade.Bind(icon, style?.Animation == DieAnimation.Fade)?.Tint((icon, style.IconColor), (range, style.Face));
        }

        private static void SetIcons(IList<Image> icons, List<DiceBehaviour> dice)
        {
            if (icons == null) return;
            // A shorter or empty page hides its unused slots without resetting them.
            int count = dice?.Count ?? 0;
            for (int i = 0; i < icons.Count; i++)
                SetIcon(icons[i], i < count ? dice[i] : null);
        }

        private static void SetVoidGlyph(Image icon, bool active)
        {
            if (icon == null) return;
            if (active)
            {
                // The orange/blue halo is baked into the glyph itself. Keep the white strokes
                // bright and desaturate the surrounding glow before applying the shared fade.
                var tint = VoidGlyphs.GetValue(icon, image => new VoidGlyph { Original = image.color });
                if (icon.sprite == tint.Mask) return;
                tint.NativeGlyph = icon.sprite;
                tint.Mask = Subtractive_IconMask.For(icon.sprite, preserveGlyph: true);
                icon.sprite = tint.Mask;
            }
            else if (VoidGlyphs.TryGetValue(icon, out var previous))
            {
                // A queued conversion can reuse the same image without rebinding its sprite.
                if (icon.sprite == previous.Mask) icon.sprite = previous.NativeGlyph;
                var color = previous.Original;
                color.a = icon.color.a;
                icon.color = color;
                VoidGlyphs.Remove(icon);
            }
        }

        private static void SetFaceColors(BattleSimpleActionUI_Dice slot, DieStyle style)
        {
            bool fade = style?.Animation == DieAnimation.Fade;
            Guaranteed_Sparkles.Bind(slot.img_diceFace, style?.Animation == DieAnimation.Sparkles);
            SetVoidGlyph(slot.imgDetailIcon_Center, fade);
            SetVoidGlyph(slot.imgIcon, fade);
            Void_Fade.Bind(slot.img_diceFace, fade)?.Tint((slot.img_diceFace, style.Face), (slot.img_diceFaceClone, style.Face),
                (slot.img_diceFaceLinearDodge, style.Glow), (slot.img_diceFaceLinearDodgeClone, style.Glow),
                (slot.txt_diceRange, style.Face), (slot.imgDetailIcon_Center, style.IconColor), (slot.imgIcon, style.IconColor));
            if (style == null) return;
            slot.img_diceFace.color = slot.img_diceFaceClone.color = style.Face;
            slot.img_diceFaceLinearDodge.color = slot.img_diceFaceLinearDodgeClone.color = style.Glow;
        }

        internal static void RefreshQueued(BattleSimpleActionUI_Dice slot, DiceBehaviour die)
        {
            slot.SetColors(die.Type, die.Detail);
            slot.SetRangeText(die);
            SetFaceColors(slot, FaceStyle(die));
            Coin_Presentation.Preview(slot, die);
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
                BEPExtraDice_Retained.AppendReserveForDisplay(keepCard.owner, dice);
                return dice;
            }

            private static void SetRange(BattleSimpleActionUI_Dice slot, DiceBehaviour die)
            {
                slot.SetRangeText(die);
                SetFaceColors(slot, FaceStyle(die));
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

            private static void Postfix(BattleDiceCardUI __instance)
            {
                SetIcons(__instance.img_behaviourDetatilList, Coin_ActionPreview.DisplayDice(__instance.CardModel));
                DieChange_Presentation.BindCard(__instance);
            }
        }

        [HarmonyPatch]
        private static class Patch_DetailRow
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIDetailCardDescSlot), nameof(UIDetailCardDescSlot.SetBehaviourInfo));
                yield return AccessTools.Method(typeof(BattleDiceCard_BehaviourDescUI), nameof(BattleDiceCard_BehaviourDescUI.SetBehaviourInfo));
            }

            private static void Postfix(DiceBehaviour behaviour, Image ___img_detail, TMPro.TextMeshProUGUI ___txt_range,
                TMPro.TextMeshProUGUI ___txt_ability)
            {
                SetIcon(___img_detail, behaviour, ___txt_range);
                var style = FaceStyle(behaviour);
                if (___txt_range != null && style != null) ___txt_range.color = style.Face;
                if (!Void_Die.IsVoid(behaviour)) return;
                // Even without a script, Ruina falls back to the original description by card ID.
                if (___txt_ability != null) ___txt_ability.text = string.Empty;
                if (___txt_range != null) ___txt_range.text = "1-1";
            }
        }

        [HarmonyPatch(typeof(BattleSimpleActionUI_Dice), nameof(BattleSimpleActionUI_Dice.SetRangeText),
            typeof(DiceBehaviour), typeof(int), typeof(int))]
        private static class Patch_RollRange
        {
            private static void Postfix(BattleSimpleActionUI_Dice __instance, DiceBehaviour behaviour)
            {
                var style = FaceStyle(behaviour);
                if (style != null) __instance.txt_diceRange.color = style.Face;
                if (Void_Die.IsVoid(behaviour)) __instance.txt_diceRange.text = "1~1";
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
                if (FaceStyle(first) != null || FaceStyle(last) != null)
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
                var die = DieChange_Presentation.BindSlot(__instance, __0);
                var style = FaceStyle(die);
                SetFaceColors(__instance, style);
                if (style == null) return;
                ___img_ActionDefeatDestoryed.color = style.Face;
                ___img_ActionDefeatDestoryedLinear.color = style.Glow;
                ___originColor = style.Face;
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
                Image ___img_diceFailFace, Image ___img_diceFailLinearDodge, Image ___img_diceActionDetail)
            {
                var style = FaceStyle(behaviour);
                bool fade = style?.Animation == DieAnimation.Fade;
                Guaranteed_Sparkles.Bind(___img_diceFace, style?.Animation == DieAnimation.Sparkles);
                SetVoidGlyph(___img_diceActionDetail, fade);
                Void_Fade.Bind(___img_diceFace, fade)?.Tint((___img_diceFace, style.Face), (___img_diceFaceSecond, style.Face),
                    (___img_diceLinearDodge, style.Glow), (___img_diceFailFace, style.Face),
                    (___img_diceFailLinearDodge, style.Glow), (___img_diceActionDetail, style.IconColor));
                if (style == null) return;
                ___img_diceFace.color = ___img_diceFaceSecond.color = ___img_diceFailFace.color = style.Face;
                ___img_tensPlaces.color = ___img_unitsPlaces.color = style.Face;
                ___img_diceLinearDodge.color = ___img_diceFailLinearDodge.color = style.Glow;
            }
        }
    }
}
