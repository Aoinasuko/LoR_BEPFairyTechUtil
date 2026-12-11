using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPKeywordSet
{
    [HarmonyPatch(typeof(BattleUnitCardsInHandUI), "Update")]
    internal static class Hand_PageActions
    {
        // The hand already polls Tab to switch speed-die targets. Give the current page
        // the first chance to handle it, then leave any unused key press to the game.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var keyDown = AccessTools.Method(typeof(Input), nameof(Input.GetKeyDown), new[] { typeof(KeyCode) });
            var switchTarget = AccessTools.Method(typeof(Hand_PageActions), nameof(ShouldSwitchTarget));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(keyDown))
                    instruction.operand = switchTarget;
                yield return instruction;
            }
        }

        private static bool ShouldSwitchTarget(KeyCode key)
        {
            if (!Input.GetKeyDown(key))
                return false;
            if (key != KeyCode.Tab)
                return true;

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            var manager = SingletonBehavior<BattleManagerUI>.Instance;
            return manager == null || (!TryHandleAt(manager.ui_unitCardsInHand, Input.mousePosition, shift) &&
                !GroupCombat_Targets.TrySwitch(manager));
        }

        internal enum Hand_Action { None, Discard, Flip }

        internal static Hand_Action GetAction(BattleDiceCardModel card, bool shift, bool selected)
        {
            if (card == null) return Hand_Action.None;
            bool burnAllowed = BattleFeatureHooks.GetHandId(card.owner, card) == null ||
                BattleFeatureHooks.CanIncinerate(card.owner, card);
            if (burnAllowed && Page_Keywords.HasIncineration(card.GetID()))
            {
                if (!shift) return Hand_Action.Discard;
                return BattleFeatureHooks.CanChoose(card) && Choice_Page.IsChoice(card) ? Hand_Action.Flip : Hand_Action.None;
            }
            return !selected && BattleFeatureHooks.CanChoose(card) && Choice_Page.IsChoice(card) ? Hand_Action.Flip : Hand_Action.None;
        }

        internal static bool TryHandleAt(BattleUnitCardsInHandUI hand, Vector2 position, bool shift)
        {
            if (Singleton<StageController>.Instance.Phase != StageController.StagePhase.ApplyLibrarianCardPhase ||
                hand == null || hand.rootobj == null || !hand.rootobj.activeInHierarchy ||
                hand.CurrentHandState != BattleUnitCardsInHandUI.HandState.BattleCard)
                return false;

            var librarian = hand.SelectedModel ?? hand.HOveredModel;
            if (librarian == null || librarian.faction != Faction.Player)
                return false;

            var selected = hand.GetSelectedCard();
            if (selected != null)
            {
                var popups = SingletonBehavior<UI.UIPopupWindowManager>.Instance;
                if (popups != null && popups.popupPanels != null && popups.AllCheckOpen()) return false;
            }
            RectTransform hit = null;
            var view = selected != null ? selected : HoveredCard(position, out hit);
            if (view == null || hand.GetCardUIList()?.Contains(view) != true ||
                (!librarian.allyCardDetail.GetHand().Contains(view.CardModel) &&
                BattleFeatureHooks.GetHandId(librarian, view.CardModel) == null))
                return false;

            var card = view.CardModel;
            if (Incineration_Runtime.IsReserved(card)) return true;
            var action = GetAction(card, shift, selected != null);
            if (action == Hand_Action.None) return false;
            var turn = view.GetComponent<Choice_TurnAnimation>();
            if (turn != null && turn.IsTurning(card))
                return true;
            if (action == Hand_Action.Discard)
            {
                // An unaffordable burn still owns this key press; it must not switch dice targets.
                Incineration_Runtime.TryStart(hand, view, librarian, card);
                return true;
            }

            if (!Choice_Page.TryFlip(card)) return false;
            if (selected != null) BattleHandSelection.ReleaseTargeting(hand);
            if (turn == null)
                turn = view.gameObject.AddComponent<Choice_TurnAnimation>();
            turn.Begin(view, hit);
            return true;
        }

        private static BattleDiceCardUI HoveredCard(Vector2 position, out RectTransform hit)
        {
            hit = null;
            var events = EventSystem.current;
            if (events == null) return null;
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = position }, hits);
            if (hits.Count == 0) return null;
            var target = hits[0].gameObject;
            hit = target.transform as RectTransform;
            return target.GetComponentInParent<BattleDiceCardUI>();
        }

    }
}
