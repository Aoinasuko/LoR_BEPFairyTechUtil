using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.CustomBattleSymbol
{
    internal static class SymbolStatsDisplay
    {
        // Library panels and battle icons are reused for other characters.
        // Remove only a tint that this feature applied.
        private sealed class Tint { internal Color Original, Applied; }
        private static readonly ConditionalWeakTable<Graphic, Tint> Tints = new ConditionalWeakTable<Graphic, Tint>();

        private static void Show(Graphic field, AtkResist original, int amount)
        {
            if (!field) return;
            if (Tints.TryGetValue(field, out var old))
            {
                if (field.color == old.Applied) field.color = old.Original;
                Tints.Remove(field);
            }
            var changed = SymbolStats.Shift(original, amount);
            if (changed == original) return;
            var color = changed > original ? new Color32(73, 169, 255, 255) : new Color32(255, 87, 87, 255);
            Tints.Add(field, new Tint { Original = field.color, Applied = color });
            field.color = color;
        }

        private static void Resistances(BookModel book, SymbolStats stats, Graphic slash, Graphic pierce, Graphic blunt,
            Graphic slashBreak, Graphic pierceBreak, Graphic bluntBreak)
        {
            Show(slash, book?.sHpResist ?? AtkResist.None, stats.Resistance(BehaviourDetail.Slash, false));
            Show(pierce, book?.pHpResist ?? AtkResist.None, stats.Resistance(BehaviourDetail.Penetrate, false));
            Show(blunt, book?.hHpResist ?? AtkResist.None, stats.Resistance(BehaviourDetail.Hit, false));
            Show(slashBreak, book?.sBpResist ?? AtkResist.None, stats.Resistance(BehaviourDetail.Slash, true));
            Show(pierceBreak, book?.pBpResist ?? AtkResist.None, stats.Resistance(BehaviourDetail.Penetrate, true));
            Show(bluntBreak, book?.hBpResist ?? AtkResist.None, stats.Resistance(BehaviourDetail.Hit, true));
        }

        [HarmonyPatch]
        private static class LibraryPanel
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var type = typeof(UICharacterStatInfoPanel);
                yield return AccessTools.Method(type, nameof(UICharacterStatInfoPanel.SetData), new[] { typeof(BookModel) });
                yield return AccessTools.Method(type, nameof(UICharacterStatInfoPanel.SetData), new[] { typeof(UnitDataModel) });
                yield return AccessTools.Method(type, nameof(UICharacterStatInfoPanel.SetDataCalculated));
            }

            private static void Postfix(UICharacterStatInfoPanel __instance, object __0)
            {
                var book = __0 as BookModel ?? (__0 as UnitDataModel)?.bookItem;
                var stats = SymbolStats.For(book);
                Display(__instance, book, stats);
                // These two slots read the XML fields rather than the current book.
                if (stats.SpeedDice != 0) __instance.speedDiceNumText.text = book.SpeedDiceNum.ToString();
                if (stats.MaxLight != 0) __instance.playpointText.text = book.GetMaxPlayPoint().ToString();
                if (__0 is BookModel && (stats.Hp != 0 || stats.Break != 0))
                {
                    var owner = book.owner ?? book.basicBookOwner;
                    __instance.hpText.text = owner.MaxHp.ToString();
                    __instance.breakText.text = owner.Break.ToString();
                }
            }
        }

        private static void Display(UICharacterStatInfoPanel panel, BookModel book, SymbolStats stats) =>
            Resistances(book, stats, panel.resistSlash, panel.resistPentrate, panel.resistHit,
                panel.resistBreakSlash, panel.resistBreakPentrate, panel.resistBreakHit);

        [HarmonyPatch(typeof(UICharacterStatInfoPanel), nameof(UICharacterStatInfoPanel.SetUnknown))]
        private static class UnknownPanel
        {
            private static void Postfix(UICharacterStatInfoPanel __instance) => Display(__instance, null, default);
        }

        [HarmonyPatch(typeof(BattleUnitInformationUI), nameof(BattleUnitInformationUI.SetOpenData))]
        private static class BattlePanel
        {
            private static void Postfix(BattleUnitInformationUI __instance, BattleUnitModel unit)
            {
                var hp = __instance.hpResists;
                var bp = __instance.bpResists;
                var book = unit.IsBreakLifeZero() ? null : unit.Book;
                Resistances(book, SymbolStats.For(book), hp[0].frame, hp[1].frame, hp[2].frame,
                    bp[0].frame, bp[1].frame, bp[2].frame);
            }
        }

        // Emotion levels and passives are applied after the book's maximum.
        // Vanilla allocates only 13 icons and then indexes the list directly.
        [HarmonyPatch(typeof(BattleUnitCostUI), nameof(BattleUnitCostUI.SetCurrentMaxCost))]
        private static class LightSlots
        {
            private static void Prefix(int __0, List<BattleUnitCostUI.CostBattleUIImage> ___costLists,
                GameObject ___prefab_cost, RectTransform ___lowerLine, ref int ___fixedMaxcost, BattleUnitView ____view)
            {
                if (__0 <= ___costLists.Count || SymbolStats.For(____view?.model?.Book).MaxLight <= 0) return;
                while (___costLists.Count < __0)
                {
                    var item = Object.Instantiate(___prefab_cost, ___lowerLine);
                    ___costLists.Add(new BattleUnitCostUI.CostBattleUIImage(item));
                }
                ___fixedMaxcost = ___costLists.Count;
            }
        }
    }
}
