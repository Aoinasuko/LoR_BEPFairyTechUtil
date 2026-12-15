using System;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPFTU.CustomBattleSymbol
{
    // Calculate from the wearer's current inventory. Neither the book definition
    // nor a saved book instance should retain a bonus after changing equipment.
    internal struct SymbolStats
    {
        internal int Hp, Break, Speed, SpeedDice, StartHand, StartLight, MaxLight;
        private int slash, pierce, blunt, slashBreak, pierceBreak, bluntBreak;

        internal static SymbolStats For(BookModel book)
        {
            var owner = book?.owner ?? book?.basicBookOwner;
            if (owner == null || owner.bookItem != book || owner.giftInventory == null) return default;
            var total = new SymbolStats();
            foreach (var gift in owner.giftInventory.GetEquippedList())
            {
                var symbol = Catalog.Find(gift);
                if (symbol == null) continue;
                total.Hp += symbol.Info.Stat.Hp;
                total.Break += symbol.Info.Stat.Break;
                total.Speed += symbol.Speed;
                total.SpeedDice += symbol.SpeedDice;
                total.StartHand += symbol.StartHand;
                total.StartLight += symbol.StartLight;
                total.MaxLight += symbol.MaxLight;
                total.slash += symbol.SResist;
                total.pierce += symbol.PResist;
                total.blunt += symbol.HResist;
                total.slashBreak += symbol.SBResist;
                total.pierceBreak += symbol.PBResist;
                total.bluntBreak += symbol.HBResist;
            }
            return total;
        }

        internal int Resistance(BehaviourDetail detail, bool stagger)
        {
            switch (detail)
            {
                case BehaviourDetail.Slash: return stagger ? slashBreak : slash;
                case BehaviourDetail.Penetrate: return stagger ? pierceBreak : pierce;
                case BehaviourDetail.Hit: return stagger ? bluntBreak : blunt;
                default: return 0;
            }
        }

        internal static AtkResist Shift(AtkResist resistance, int amount)
        {
            if (resistance < AtkResist.Weak || resistance > AtkResist.Immune) return resistance;
            return (AtkResist)Math.Max((int)AtkResist.Weak, Math.Min((int)AtkResist.Immune, (int)resistance + amount));
        }

        // Limit the contribution from symbols without reducing an already
        // higher value supplied by a mod, or raising a scripted zero.
        internal static int Adjust(int value, int amount, int minimum, int maximum)
        {
            if (amount == 0) return value;
            if (amount > 0) return (int)Math.Min(Math.Max(value, maximum), (long)value + amount);
            return (int)Math.Max(Math.Min(value, minimum), (long)value + amount);
        }

        [HarmonyPatch(typeof(BookModel))]
        private static class BookStats
        {
            [HarmonyPostfix, HarmonyPatch(nameof(BookModel.SpeedMin), MethodType.Getter)]
            private static void MinimumSpeed(BookModel __instance, ref int __result) =>
                __result = Adjust(__result, For(__instance).Speed, 1, 99);

            [HarmonyPostfix, HarmonyPatch(nameof(BookModel.SpeedMax), MethodType.Getter)]
            private static void MaximumSpeed(BookModel __instance, ref int __result) =>
                __result = Adjust(__result, For(__instance).Speed, 1, 99);

            [HarmonyPostfix, HarmonyPatch(nameof(BookModel.SpeedDiceNum), MethodType.Getter)]
            private static void Dice(BookModel __instance, ref int __result) =>
                __result = Adjust(__result, For(__instance).SpeedDice, 1, 10);

            // Buffs can subtract additional dice after the base minimum.
            // The resulting count becomes the native card-slot list capacity.
            [HarmonyPostfix, HarmonyPatch(nameof(BookModel.GetSpeedDiceRule))]
            private static void BattleDice(BookModel __instance, SpeedDiceRule __result)
            {
                if (__result != null && __result.diceNum < 0 && For(__instance).SpeedDice < 0)
                    __result.diceNum = 0;
            }

            [HarmonyPostfix, HarmonyPatch(nameof(BookModel.GetStartDraw))]
            private static void Hand(BookModel __instance, ref int __result) =>
                __result = Adjust(__result, For(__instance).StartHand, 0, int.MaxValue);

            [HarmonyPostfix, HarmonyPatch(nameof(BookModel.GetStartPlayPoint))]
            private static void StartingLight(BookModel __instance, ref int __result) =>
                __result = Adjust(__result, For(__instance).StartLight, 0, 13);

            [HarmonyPostfix, HarmonyPatch(nameof(BookModel.GetMaxPlayPoint))]
            private static void MaximumLight(BookModel __instance, ref int __result) =>
                __result = Adjust(__result, For(__instance).MaxLight, 1, 13);

            [HarmonyPostfix, HarmonyPatch(nameof(BookModel.GetResistHP))]
            private static void ResistHp(BookModel __instance, BehaviourDetail __0, ref AtkResist __result) =>
                __result = Shift(__result, For(__instance).Resistance(__0, false));

            [HarmonyPostfix, HarmonyPatch(nameof(BookModel.GetResistBP))]
            private static void ResistBreak(BookModel __instance, BehaviourDetail __0, ref AtkResist __result) =>
                __result = Shift(__result, For(__instance).Resistance(__0, true));
        }

        // Native gifts already add HP and Break. Only constrain penalties that
        // would cause a librarian to enter a wave dead or staggered.
        [HarmonyPatch(typeof(GiftInventory))]
        private static class Vitals
        {
            [HarmonyPostfix, HarmonyPatch(nameof(GiftInventory.GetStatBonus_Hp))]
            private static void Hp(UnitDataModel ____owner, ref int __result)
            {
                var book = ____owner?.bookItem;
                if (__result < 0 && For(book).Hp < 0)
                    __result = Math.Max(__result, 1 - book.HP + book.HpReduction);
            }

            [HarmonyPostfix, HarmonyPatch(nameof(GiftInventory.GetStatBonus_Break))]
            private static void Break(UnitDataModel ____owner, ref int __result)
            {
                var book = ____owner?.bookItem;
                if (__result < 0 && For(book).Break < 0) __result = Math.Max(__result, 1 - book.Break);
            }
        }

        [HarmonyPatch(typeof(BattlePlayingCardSlotDetail), nameof(BattlePlayingCardSlotDetail.GetMaxPlayPoint))]
        private static class BattleLight
        {
            private static void Postfix(BattleUnitModel ____self, ref int __result)
            {
                // Negative Light after additional penalties indexes the HUD below zero.
                if (__result < 0 && For(____self.Book).MaxLight < 0) __result = 0;
                if (__result != 1) return;
                // These three books bypass BookModel.GetMaxPlayPoint entirely.
                var book = ____self.Book;
                var id = book.GetBookClassInfoId();
                if (id == 100001 || id == 100002 || id == 100003)
                    __result = Adjust(__result, For(book).MaxLight, 1, 13);
            }
        }
    }
}
