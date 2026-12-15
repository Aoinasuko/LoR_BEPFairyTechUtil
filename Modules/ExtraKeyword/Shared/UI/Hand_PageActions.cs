using System.Collections.Generic;
using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPKeywordSet
{
    [HarmonyPatch(typeof(BattleUnitCardsInHandUI), "Update")]
    internal static class Hand_PageActions
    {
        // Poll page actions at the hand's native Tab check. Only an unhandled
        // Tab press can fall through to cycling the speed-die target.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var keyDown = typeof(Input).Method(nameof(Input.GetKeyDown), new[] { typeof(KeyCode) });
            var switchTarget = typeof(Hand_PageActions).Method(nameof(ShouldSwitchTarget));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(keyDown))
                    instruction.operand = switchTarget;
                yield return instruction;
            }
        }

        private static bool ShouldSwitchTarget(KeyCode key)
        {
            if (key != KeyCode.Tab) return Input.GetKeyDown(key);
            // Shift+Tab in a single frame is one Tab action, never a second Shift action.
            if (!Input.GetKeyDown(KeyCode.Tab))
            {
                if (Input.GetKeyDown(KeyCode.A)) key = KeyCode.A;
                else if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
                    key = KeyCode.LeftShift;
                else return false;
            }

            var manager = SingletonBehavior<BattleManagerUI>.Instance;
            if (manager == null) return key == KeyCode.Tab;
            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (TryHandleAt(manager.ui_unitCardsInHand, Input.mousePosition, key, shiftHeld)) return false;
            return key == KeyCode.Tab && !GroupCombat_Targets.TrySwitch(manager);
        }

        internal enum Hand_Action { None, Discard, Flip }

        internal static Hand_Action ResolveAction(KeyCode key, bool shiftHeld, bool selected, bool canBurn, bool canFlip,
            KeyCode? burnKey, KeyCode? flipKey)
        {
            if (key == KeyCode.RightShift) key = KeyCode.LeftShift;
            // Preserve Shift+Tab for the other face of a burnable page.
            if (key == KeyCode.Tab && shiftHeld && canBurn && canFlip && (flipKey ?? KeyCode.Tab) == key)
                return Hand_Action.Flip;
            if (canBurn && burnKey == key) return Hand_Action.Discard;
            if (canFlip && flipKey == key) return Hand_Action.Flip;
            if (key != KeyCode.Tab) return Hand_Action.None;
            if (canBurn && !burnKey.HasValue && !shiftHeld) return Hand_Action.Discard;
            return canFlip && !flipKey.HasValue && !selected ? Hand_Action.Flip : Hand_Action.None;
        }

        private static Hand_Action GetAction(BattleDiceCardModel card, BattleUnitModel librarian,
            KeyCode key, bool shiftHeld, bool selected)
        {
            var id = card.GetID();
            bool canBurn = Page_Keywords.HasIncineration(id) && (BattleFeatureHooks.GetHandId(librarian, card) == null ||
                BattleFeatureHooks.CanIncinerate(librarian, card));
            bool canFlip = BattleFeatureHooks.CanChoose(card) && Choice_Page.IsChoice(card);
            return ResolveAction(key, shiftHeld, selected, canBurn, canFlip,
                Page_Keywords.ActionKey<BEPExtraKeyword_Incineration>(id), Page_Keywords.ActionKey<BEPExtraKeyword_Choice>(id));
        }

        private static bool TryHandleAt(BattleUnitCardsInHandUI hand, Vector2 position, KeyCode key, bool shiftHeld)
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
            if (view == null || view.CardModel == null || hand.GetCardUIList()?.Contains(view) != true ||
                (!DeckExtension.Hand(librarian.allyCardDetail).Contains(view.CardModel) &&
                BattleFeatureHooks.GetHandId(librarian, view.CardModel) == null))
                return false;

            var card = view.CardModel;
            if (Incineration_Runtime.IsReserved(card)) return true;
            var turn = view.GetComponent<Choice_TurnAnimation>();
            bool turning = turn != null && turn.IsTurning(card);
            if (!turning && Page_Keywords.Dispatch(card, librarian, selected != null, key, shiftHeld)) return true;
            var action = GetAction(card, librarian, key, shiftHeld, selected != null);
            if (action == Hand_Action.None) return false;
            if (turning) return true;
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
