using System;
using System.Collections.Generic;
using System.Reflection;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPLibraryShop
{
    // Native callbacks that expose information not available from Hermes.StageEvents.
    internal static class AccessoryBattleHooks
    {
        // The actual target can differ from play.target for redirected or additional hits.
        // The ordinary unit/Buf OnSuccessAttack callback only supplies the die.
        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.OnEventDiceAbility))]
        private static class DiceResult
        {
            private static void Postfix(BattleDiceBehavior __instance, DiceCardAbilityBase.DiceCardPassiveType dicePassiveType, BattleUnitModel target)
            {
                var play = __instance.card;
                var effect = AccessoryBattle.For(play?.owner);
                if (effect == null) return;
                try
                {
                    var opponent = target ?? __instance.TargetDice?.card?.owner ?? play.target;
                    switch (dicePassiveType)
                    {
                        case DiceCardAbilityBase.DiceCardPassiveType.SuccessAtk:
                            // Some frameworks also emit SuccessAtk for mass hits. AreaHit carries
                            // the individual victim for both mass-attack ranges.
                            var range = play.card?.GetSpec()?.Ranged;
                            if (range != CardRange.FarArea && range != CardRange.FarAreaEach)
                                effect.OnHit(__instance, opponent);
                            break;
                        case DiceCardAbilityBase.DiceCardPassiveType.WinParryingAtk:
                        case DiceCardAbilityBase.DiceCardPassiveType.WinParryingDfn:
                            effect.OnClashWin(__instance, opponent);
                            break;
                        case DiceCardAbilityBase.DiceCardPassiveType.LoseParrying:
                            effect.OnClashLose(__instance, opponent);
                            break;
                    }
                }
                catch (Exception ex) { AccessoryBattle.Report(effect, ex); }
            }
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnSucceedAreaAttack))]
        private static class AreaHit
        {
            private static void Postfix(BattleUnitModel __instance, BattleDiceBehavior behavior, BattleUnitModel target)
            {
                var effect = AccessoryBattle.For(__instance);
                try { effect?.OnHit(behavior, target); }
                catch (Exception ex) { AccessoryBattle.Report(effect, ex); }
            }
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.OnDiscardByAbility))]
        private static class Discarded
        {
            private static void Postfix(BattleUnitModel __instance, List<BattleDiceCardModel> cards)
            {
                var effect = AccessoryBattle.For(__instance);
                if (effect == null || cards == null) return;
                foreach (var card in cards)
                {
                    if (card == null) continue;
                    try { effect.OnDiscard(card); }
                    catch (Exception ex) { AccessoryBattle.Report(effect, ex); }
                }
            }
        }

        [HarmonyPatch(typeof(BattleUnitModel), nameof(BattleUnitModel.TakeDamage))]
        private static class IncomingDamage
        {
            private static void Prefix(BattleUnitModel __instance, ref int v, DamageType type, BattleUnitModel attacker, out float __state)
            {
                if (type == DamageType.Attack && v > 0 && !__instance.IsDead())
                {
                    var effect = AccessoryBattle.For(__instance);
                    if (effect != null)
                    {
                        try { v = Math.Max(0, effect.ModifyIncomingAttack(attacker, v)); }
                        catch (Exception ex) { AccessoryBattle.Report(effect, ex); }
                    }
                }
                __state = __instance.hp;
            }

            private static void Postfix(BattleUnitModel __instance, BattleUnitModel attacker, float __state, int __result)
            {
                // AfterTakeDamage precedes the native HP floor and death check.
                float hp = __instance.hp;
                if (__result <= 0 || hp <= 0 || hp >= __state || __instance.IsDead()) return;
                var effect = AccessoryBattle.For(__instance);
                try { effect?.OnTakeDamage(attacker, Mathf.CeilToInt(__state - hp)); }
                catch (Exception ex) { AccessoryBattle.Report(effect, ex); }
            }
        }

        // Both properties are read before a BattleUnitModel or its passives exist.
        [HarmonyPatch]
        private static class BaseHealth
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return typeof(UnitDataModel).Property(nameof(UnitDataModel.MaxHp)).GetGetMethod();
                yield return typeof(UnitDataModel).Property(nameof(UnitDataModel.StartHp)).GetGetMethod();
            }

            private static void Postfix(UnitDataModel __instance, ref int __result)
            {
                var book = __instance.bookItem;
                if (book == null) return;
                var def = __instance.EnemyUnitId != LorId.None
                    ? EnemyDeckAccessories.Find(book.ClassInfo?.DeckId) : ShopEconomy.Equipped(book);
                if (def == null) return;
                var effect = def.Script.Stats;
                try
                {
                    int bonus = effect.GetMaxHpBonus(__instance);
                    if (bonus != 0) __result = (int)Math.Max(1, Math.Min(int.MaxValue, (long)__result + bonus));
                }
                catch (Exception ex) { AccessoryBattle.Report(effect, ex); }
            }
        }
    }
}
