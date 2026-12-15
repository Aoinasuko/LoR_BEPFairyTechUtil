using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using DeviceOfHermes;
using HarmonyLib;
using Team = BattleParryingManager.ParryingTeam;

namespace BEPKeywordSet
{
    [HarmonyPatch]
    public sealed class BEPExtraDice_Subtractive : BEPExtraDice_Base
    {
        private static readonly AccessTools.FieldRef<BattleParryingManager, Team> Winner =
            typeof(BattleParryingManager).FieldRefAccess<Team>("_currentWinnerTeam");
        private static readonly AccessTools.FieldRef<BattleParryingManager, Team> Loser =
            typeof(BattleParryingManager).FieldRefAccess<Team>("_currentLoserTeam");
        private static readonly AccessTools.FieldRef<BattleDiceBehavior, int> FinalRoll =
            typeof(BattleDiceBehavior).FieldRefAccess<int>("_diceFinalResultValue");

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return typeof(BattleParryingManager).Method("ActionPhaseAtkVSAtk");
            yield return typeof(BattleParryingManager).Method("ActionPhaseAtkVSDfn");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var hit = typeof(BattleDiceBehavior).Method(nameof(BattleDiceBehavior.GiveDamage));
            var guard = typeof(BattleDiceBehavior).Method(nameof(BattleDiceBehavior.SetDamageRedution));
            var clashHit = typeof(BEPExtraDice_Subtractive).Method(nameof(GiveClashDamage));
            var guardHit = typeof(BEPExtraDice_Subtractive).Method(nameof(ApplyGuardReduction));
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
