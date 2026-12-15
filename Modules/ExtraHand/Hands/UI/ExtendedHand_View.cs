using System.Collections.Generic;
using System.Reflection.Emit;
using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    internal sealed class ExtendedHand_View : MonoBehaviour
    {
        private BattleUnitCardsInHandUI hand;
        private Toggle ego;
        private ExtendedHand_Menu menu;
        private BattleUnitModel owner;
        private ExtendedHand_Definition selected;
        private bool dirty;
        private bool redrawAfterTargeting;
        private int pageIndex;
        private readonly List<ExtendedHand_Definition> choices = new List<ExtendedHand_Definition>();
        private readonly List<int> counts = new List<int>();

        private void OnEnable() => ExtendedHand_Runtime.Changed += OnChanged;

        private void OnDisable()
        {
            ExtendedHand_Runtime.Changed -= OnChanged;
            Close();
        }

        private void OnDestroy()
        {
            if (menu != null) Destroy(menu.gameObject);
        }

        private void OnChanged(BattleUnitModel unit)
        {
            if (unit == owner) dirty = true;
        }

        private void Close()
        {
            owner = null;
            selected = null;
            pageIndex = 0;
            dirty = false;
            redrawAfterTargeting = false;
            if (menu != null) menu.Hide();
        }

        private void LateUpdate()
        {
            if (hand == null || !hand.IsActivated())
            {
                if (owner != null) Close();
                return;
            }
            if (!dirty && !redrawAfterTargeting) return;
            var targeting = hand.GetSelectedCard();
            if (targeting != null)
            {
                if (ExtendedHand_Runtime.GetHandId(owner, targeting.CardModel) == selected?.Id)
                {
                    // Update the picker immediately, including hiding it when the last
                    // extra page leaves, without rebuilding the slot being aimed.
                    if (dirty)
                    {
                        Refresh();
                        redrawAfterTargeting = true;
                    }
                    return;
                }
                BattleHandSelection.ReleaseTargeting(hand);
            }
            hand.UpdateCardList();
        }

        private void Refresh()
        {
            dirty = false;
            redrawAfterTargeting = false;
            var current = hand.SelectedModel ?? hand.HOveredModel;
            if (current != owner)
            {
                Close();
                owner = current;
            }
            if (owner == null || owner.faction != Faction.Player || !hand.IsActivated())
            {
                Close();
                return;
            }
            choices.Clear();
            counts.Clear();
            foreach (var type in ExtendedHand_Catalog.All)
            {
                int count = ExtendedHand_Runtime.GetPages(owner, type.Id).Count;
                if (count == 0) continue;
                choices.Add(type);
                counts.Add(count);
            }
            int index = choices.IndexOf(selected);
            if (index < 0)
            {
                selected = null;
                pageIndex = 0;
            }
            if (choices.Count == 0)
            {
                if (menu != null) menu.Hide();
                return;
            }
            int capacity = Mathf.Max(1, hand.GetCardUIList().Count);
            int pages = index < 0 ? 1 : 1 + (counts[index] - 1) / capacity;
            pageIndex = Mathf.Clamp(pageIndex, 0, pages - 1);
            if (menu == null)
                menu = ExtendedHand_Menu.Create(ego, hand.GetCardUIList()[0].txt_cardName, Select, ChangePage);
            menu.Show(choices, counts, selected, ego.isOn, DeckExtension.Hand(owner.allyCardDetail).Count, pageIndex, pages);
        }

        private void Select(ExtendedHand_Definition type)
        {
            if (hand.GetSelectedCard() != null) BattleHandSelection.ReleaseTargeting(hand);
            // Turning off E.G.O lets its own toggle restore its visuals and hand state.
            if (ego.isOn) ego.isOn = false;
            selected = type;
            pageIndex = 0;
            hand.UpdateCardList();
        }

        private void ChangePage(int direction)
        {
            if (hand.GetSelectedCard() != null) BattleHandSelection.ReleaseTargeting(hand);
            pageIndex += direction;
            hand.UpdateCardList();
        }

        internal static ExtendedHand_Definition DisplayedType(BattleDiceCardUI slot)
        {
            var hand = SingletonBehavior<BattleManagerUI>.Instance?.ui_unitCardsInHand;
            if (hand == null || !hand.IsActivated() || hand.CurrentHandState != BattleUnitCardsInHandUI.HandState.BattleCard ||
                !hand.GetCardUIList().Contains(slot)) return null;
            var view = hand.GetComponent<ExtendedHand_View>();
            return view?.selected != null && ExtendedHand_Runtime.GetHandId(view.owner, slot.CardModel) == view.selected.Id
                ? view.selected : null;
        }

        // Replace only the list read by the stock hand renderer. Battle logic, AI,
        // draw effects and E.G.O all retain their native GetHand implementation.
        private static List<BattleDiceCardModel> DisplayPages(BattleAllyCardDetail cards, BattleUnitCardsInHandUI hand)
        {
            var view = hand.GetComponent<ExtendedHand_View>();
            if (view?.selected == null) return cards.GetHand();
            var pages = ExtendedHand_Runtime.GetPages(view.owner, view.selected.Id);
            int capacity = Mathf.Max(1, hand.GetCardUIList().Count);
            if (pages.Count <= capacity) return pages;
            int start = Mathf.Min(view.pageIndex, (pages.Count - 1) / capacity) * capacity;
            return pages.GetRange(start, Mathf.Min(capacity, pages.Count - start));
        }

        [HarmonyPatch(typeof(BattleUnitCardsInHandUI), nameof(BattleUnitCardsInHandUI.SetCardsObject))]
        private static class Patch_Open
        {
            private static void Prefix(BattleUnitCardsInHandUI __instance, Toggle ___toggle_ShowEgo)
            {
                var view = __instance.GetComponent<ExtendedHand_View>() ?? __instance.gameObject.AddComponent<ExtendedHand_View>();
                view.hand = __instance;
                view.ego = ___toggle_ShowEgo;
            }
        }

        [HarmonyPatch(typeof(BattleUnitCardsInHandUI), nameof(BattleUnitCardsInHandUI.UpdateCardList))]
        private static class Patch_HandList
        {
            private static void Prefix(BattleUnitCardsInHandUI __instance)
            {
                if (__instance.IsActivated()) __instance.GetComponent<ExtendedHand_View>()?.Refresh();
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var getHand = AccessTools.DeclaredMethod(typeof(BattleAllyCardDetail), nameof(BattleAllyCardDetail.GetHand));
                var display = AccessTools.DeclaredMethod(typeof(ExtendedHand_View), nameof(DisplayPages));
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(getHand))
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
                        yield return new CodeInstruction(OpCodes.Call, display);
                    }
                    else yield return instruction;
                }
            }
        }

        [HarmonyPatch(typeof(BattleUnitCardsInHandUI), nameof(BattleUnitCardsInHandUI.OnClickEgoButton))]
        private static class Patch_SwitchEgo
        {
            private static void Prefix(BattleUnitCardsInHandUI __instance)
            {
                var view = __instance.GetComponent<ExtendedHand_View>();
                if (view == null) return;
                if (view.selected != null && __instance.GetSelectedCard() != null)
                    BattleHandSelection.ReleaseTargeting(__instance);
                view.selected = null;
                view.pageIndex = 0;
                if (view.menu != null) view.menu.Collapse();
            }
        }

        [HarmonyPatch(typeof(BattleUnitCardsInHandUI), nameof(BattleUnitCardsInHandUI.Deactivate))]
        private static class Patch_Close
        {
            private static void Postfix(BattleUnitCardsInHandUI __instance) => __instance.GetComponent<ExtendedHand_View>()?.Close();
        }
    }
}
