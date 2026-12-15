using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPFTU.FavoriteFolder
{
    internal static class CombatPages
    {
        private sealed class View
        {
            internal readonly bool[] Expanded = new bool[Favorites.Count + 1];
            internal CombatLayout Layout;
        }

        private static readonly ConditionalWeakTable<UIInvenCardListScroll, View> Views =
            new ConditionalWeakTable<UIInvenCardListScroll, View>();
        private static readonly AccessTools.FieldRef<UIInvenCardListScroll, List<DiceCardItemModel>> Filtered =
            AccessTools.FieldRefAccess<UIInvenCardListScroll, List<DiceCardItemModel>>("_currentCardListForFilter");
        private static readonly AccessTools.FieldRef<UIInvenCardListScroll, UICustomScrollBar> ScrollBar =
            AccessTools.FieldRefAccess<UIInvenCardListScroll, UICustomScrollBar>("scrollBar");

        internal static bool IsFolder(GameObject hit)
        {
            var slot = hit ? hit.GetComponentInParent<UIInvenCardSlot>() : null;
            return slot && slot.IsEmpty && slot.GetComponentInChildren<CombatTile>();
        }

        internal static void Refresh()
        {
            var ui = UI.UIController.Instance;
            if (!ui) return;
            UIInvenCardListScroll list;
            if (ui.CurrentUIPhase == UIPhase.Librarian_CardList)
                list = ((UICardPanel)ui.GetUIPanel(UIPanelType.Page)).InvenCardList;
            else if (ui.CurrentUIPhase == UIPhase.BattleSetting)
            {
                var editor = ((UIBattleSettingPanel)ui.GetUIPanel(UIPanelType.BattleSetting)).EditPanel;
                if (!editor.isOpen || editor.CurrentState != UIBattleSettingEditTap.BattleCard) return;
                list = editor.BattleCardPanel.InvenCardList;
            }
            else return;
            if (list && list.isActiveAndEnabled) Refresh(list, 0);
        }

        internal static void Toggle(UIInvenCardListScroll list, int number)
        {
            var expanded = Views.GetOrCreateValue(list).Expanded;
            expanded[number] = !expanded[number];
            UISoundManager.instance.PlayEffectSound(UISoundType.Ui_Click);
            Refresh(list, ScrollBar(list).Top);
        }

        private static void Refresh(UIInvenCardListScroll list, float top)
        {
            list.HideDetailSlotByInventory();
            list.currentOverSlot = null;
            var bar = ScrollBar(list);
            bar.scrollRect.StopMovement();
            list.ApplyFilterAll();
            // ApplyFilterAll resets the scrollbar. Keep a clicked folder in place
            // when expanding or collapsing it further down the inventory.
            var viewport = bar.scrollRect.viewport ? bar.scrollRect.viewport : (RectTransform)bar.scrollRect.transform;
            float max = Mathf.Max(0, bar.scrollRect.content.rect.height - viewport.rect.height);
            bar.SetScrollVector(new Vector2(0, Mathf.Clamp(top, 0, max)));
            list.OnChangeScrollValue();
        }

        [HarmonyPatch(typeof(UIInvenCardListScroll), nameof(UIInvenCardListScroll.OpenInit))]
        private static class Open
        {
            private static void Prefix(UIInvenCardListScroll __instance) => Views.Remove(__instance);
        }

        [HarmonyPatch(typeof(UIInvenCardListScroll), nameof(UIInvenCardListScroll.ApplyFilterAll))]
        private static class Filter
        {
            private static void Prefix(UIInvenCardListScroll __instance) =>
                Views.GetOrCreateValue(__instance).Layout = null;
        }

        // Only the grid window, scrollbar and controller navigation consume the
        // projection. Other features (e.g. bulk sales) still see every filtered card.
        [HarmonyPatch]
        private static class Grid
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var type = typeof(UIInvenCardListScroll);
                yield return AccessTools.Method(type, "GetMaxRow");
                yield return AccessTools.Method(type, nameof(UIInvenCardListScroll.GetCurrentPageList));
                yield return AccessTools.Method(type, nameof(UIInvenCardListScroll.OnSelectDownSelectableObject));
            }

            private static List<DiceCardItemModel> Visible(UIInvenCardListScroll list)
            {
                var view = Views.GetOrCreateValue(list);
                if (view.Layout == null) view.Layout = CombatLayout.Build(Filtered(list), Favorites.Folder, view.Expanded);
                return view.Layout.Cards;
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var field = AccessTools.Field(typeof(UIInvenCardListScroll), "_currentCardListForFilter");
                var visible = AccessTools.Method(typeof(Grid), nameof(Visible));
                foreach (var code in instructions)
                {
                    if (code.LoadsField(field))
                    {
                        code.opcode = OpCodes.Call;
                        code.operand = visible;
                    }
                    yield return code;
                }
            }
        }

        [HarmonyPatch(typeof(UIInvenCardListScroll), nameof(UIInvenCardListScroll.SetCardsData))]
        private static class Bind
        {
            private static void Postfix(UIInvenCardListScroll __instance, int ___curRow, int ___column,
                List<UIOriginCardSlot> ___slotList)
            {
                if (!Views.TryGetValue(__instance, out var view) || view.Layout == null) return;
                int first = ___curRow * ___column;
                for (int i = 0; i < ___slotList.Count; i++)
                {
                    var slot = (UIInvenCardSlot)___slotList[i];
                    int number = first + i < view.Layout.Headers.Count ? view.Layout.Headers[first + i] : 0;
                    CombatTile.Bind(__instance, slot, number, view.Layout.Counts[number], view.Expanded[number]);
                }
            }
        }

        // The native controller sends Submit to the slot even when its card is empty.
        [HarmonyPatch(typeof(UIInvenCardSlot), nameof(UIInvenCardSlot.OnPointerClick))]
        private static class Submit
        {
            private static bool Prefix(UIInvenCardSlot __instance, BaseEventData __0)
            {
                if (!__instance.IsEmpty) return true;
                var tile = __instance.GetComponentInChildren<CombatTile>();
                if (!tile) return true;
                if (!(__0 is PointerEventData pointer) || pointer.button == PointerEventData.InputButton.Left)
                    tile.Toggle();
                return false;
            }
        }
    }
}
