using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Team = BattleParryingManager.ParryingTeam;

namespace BEPKeywordSet
{
    [HarmonyPatch]
    public sealed class BEPExtraDice_Subtractive : BEPExtraDice_Base
    {
        private static readonly AccessTools.FieldRef<BattleParryingManager, Team> Winner =
            AccessTools.FieldRefAccess<BattleParryingManager, Team>("_currentWinnerTeam");
        private static readonly AccessTools.FieldRef<BattleParryingManager, Team> Loser =
            AccessTools.FieldRefAccess<BattleParryingManager, Team>("_currentLoserTeam");
        private static readonly AccessTools.FieldRef<BattleDiceBehavior, int> FinalRoll =
            AccessTools.FieldRefAccess<BattleDiceBehavior, int>("_diceFinalResultValue");

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(BattleParryingManager), "ActionPhaseAtkVSAtk");
            yield return AccessTools.Method(typeof(BattleParryingManager), "ActionPhaseAtkVSDfn");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var hit = AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GiveDamage));
            var guard = AccessTools.Method(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.SetDamageRedution));
            var clashHit = AccessTools.Method(typeof(BEPExtraDice_Subtractive), nameof(GiveClashDamage));
            var guardHit = AccessTools.Method(typeof(BEPExtraDice_Subtractive), nameof(ApplyGuardReduction));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(hit))
                {
                    // Keep the original branch target on the first replacement instruction.
                    instruction.opcode = OpCodes.Ldarg_0;
                    instruction.operand = null;
                    yield return instruction;
                    yield return new CodeInstruction(OpCodes.Call, clashHit);
                    continue;
                }
                if (instruction.Calls(guard))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = guardHit;
                }
                yield return instruction;
            }
        }

        private static void ApplyGuardReduction(BattleDiceBehavior die, int guardRoll)
        {
            // Vanilla applies this only when Guard loses. Its roll is already
            // included in the subtractive die's hit, for both HP and stagger.
            die.SetDamageRedution(Subtractive_Die.IsSubtractive(die.behaviourInCard) ? 0 : guardRoll);
        }

        private static void GiveClashDamage(BattleDiceBehavior die, BattleUnitModel target, BattleParryingManager manager)
        {
            var opponent = Subtractive_Die.IsSubtractive(die.behaviourInCard) ? Loser(manager) : null;
            if (opponent?.playingCard?.currentBehavior == null || opponent.unit != target ||
                Winner(manager)?.playingCard?.currentBehavior != die)
            {
                die.GiveDamage(target);
                return;
            }

            // The winner is already decided. Before-damage and on-hit abilities
            // read the reduced roll during the native hit; the clash log and later
            // uses of this die still see their own roll.
            ref int roll = ref FinalRoll(die);
            int original = roll;
            try
            {
                roll = Math.Max(1, original - opponent.GetDiceValue());
                die.GiveDamage(target);
            }
            finally
            {
                roll = original;
            }
        }
    }
}
