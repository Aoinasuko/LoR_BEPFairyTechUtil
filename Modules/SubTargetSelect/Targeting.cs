using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LOR_BattleUnit_UI;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPFTU.SubTargetSelect
{
    public sealed class Entry : ModInitializer
    {
        public override void OnInitializeMod()
        {
            const string id = "bep.fairytechutil.subtargetselect";
            if (!Harmony.HasAnyPatches(id)) new Harmony(id).PatchAll(typeof(Entry).Assembly);
        }
    }

    [HarmonyPatch(typeof(SpeedDiceUI), "OnClickSpeedDice")]
    internal static class Targeting
    {
        private static readonly List<BattleUnitTargetArrowUI> previews = new List<BattleUnitTargetArrowUI>();

        private static bool ShiftHeld() => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        // Intercept before the game spends the page, closes the hand and resets the cursor.
        private static bool Prefix(SpeedDiceUI __instance)
        {
            if (!ShiftHeld() || Singleton<StageController>.Instance.Phase != StageController.StagePhase.ApplyLibrarianCardPhase)
                return true;
            var ui = SingletonBehavior<BattleManagerUI>.Instance;
            var hand = ui.ui_unitCardsInHand;
            var owner = hand.SelectedModel;
            var page = hand.GetSelectedCard()?.CardModel;
            if (page == null || owner?.faction != Faction.Player) return true;
            int limit = Selection.Limit(page);
            if (limit <= 0) return true;

            var unit = __instance.view.model;
            int slot = __instance.OrderOfDice;
            if (unit == owner || !Selection.CanSelect(unit, slot)) return false;
            if (unit.faction == owner.faction)
            {
                // Some mass attacks also hit allies who cannot be selected as the main target.
                var affection = page.GetSpec().affection;
                if (!Selection.IsMass(page) || (affection != CardAffection.All && affection != CardAffection.Passive) ||
                    !unit.IsTargetable(owner))
                    return false;
            }
            else if (!BattleUnitModel.IsTargetableUnit(page, owner, unit, slot)) return false;

            Selection.Toggle(owner, page, unit, slot, limit);
            SingletonBehavior<BattleSoundManager>.Instance.PlaySound(EffectSoundType.UI_CLICK, __instance.transform.position);
            DrawPreviews(ui);
            return false;
        }

        private static void DrawPreviews(BattleManagerUI ui)
        {
            var source = ui.selectedAllyDice;
            if (source == null) return;
            int count = 0;
            foreach (var pick in Selection.Picks)
            {
                var die = pick.target.view.speedDiceSetterUI.GetSpeedDiceByIndex(pick.targetSlotOrder);
                if (die == null) continue;
                if (count < previews.Count)
                    previews[count].ChangeTransform(source.transform, die.transform);
                else
                {
                    var arrow = ui.ui_TargetArrow.DrawPreviewTargetLine(source.transform, die.transform,
                        Faction.Player, isParrying: false, istargetarrow: true, heightparam: 2);
                    arrow.lineRenderer.widthCurve = ui.ui_TargetArrow.thinWidth;
                    previews.Add(arrow);
                }
                count++;
            }
            TrimPreviews(count);
        }

        private static void TrimPreviews(int count)
        {
            for (int i = previews.Count - 1; i >= count; i--)
            {
                var arrow = previews[i];
                previews.RemoveAt(i);
                if (arrow != null) Object.Destroy(arrow.gameObject);
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.AddCard))]
        private static class Patch_Placement
        {
            private static void Postfix(BattlePlayingCardSlotDetail __instance, BattleUnitModel ____self,
                BattleDiceCardModel card, bool isEnemyAuto, bool __runOriginal)
            {
                if (!__runOriginal || isEnemyAuto || Selection.Picks.Count == 0 || !Selection.Matches(____self, card)) return;
                int slot = ____self.cardOrder;
                if (slot >= 0 && slot < __instance.cardAry.Count)
                    Selection.Apply(__instance.cardAry[slot]);
            }
        }

        [HarmonyPatch]
        private static class Patch_EndSelection
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var hand = typeof(BattleUnitCardsInHandUI);
                yield return AccessTools.Method(hand, nameof(BattleUnitCardsInHandUI.SetSelectedCardUI));
                yield return AccessTools.Method(hand, nameof(BattleUnitCardsInHandUI.Deactivate));
                yield return AccessTools.Method(hand, nameof(BattleUnitCardsInHandUI.SetCloseStartBattle));
            }

            private static void Postfix()
            {
                Selection.Clear();
                TrimPreviews(0);
            }
        }
    }
}
