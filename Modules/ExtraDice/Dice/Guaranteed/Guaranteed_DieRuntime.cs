using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using LOR_DiceSystem;
using Decision = BattleParryingManager.ParryingDecisionResult;
using Team = BattleParryingManager.ParryingTeam;

namespace BEPKeywordSet
{
    public sealed class BEPExtraDice_Guaranteed : BEPExtraDice_Base
    {
        private static bool IsMass(BattleDiceBehavior die)
        {
            var range = die.card?.card?.XmlData?.Spec?.Ranged;
            return range == CardRange.FarArea || range == CardRange.FarAreaEach;
        }

        private static bool WinsAutomatically(BattleDiceBehavior die, BattleDiceBehavior opponent) =>
            Guaranteed_Die.IsGuaranteed(die?.behaviourInCard) && opponent?.behaviourInCard != null &&
            !Guaranteed_Die.IsGuaranteed(opponent.behaviourInCard) && !die.DiceDestroyed && !opponent.DiceDestroyed &&
            !IsMass(die) && !IsMass(opponent);

        internal static Decision Resolve(BattleDiceBehavior enemy, BattleDiceBehavior librarian, Decision nativeResult)
        {
            if (WinsAutomatically(enemy, librarian)) return Decision.WinEnemy;
            if (WinsAutomatically(librarian, enemy)) return Decision.WinLibrarian;
            return nativeResult;
        }

        // Decision() rolls both dice before this comparison, then dispatches the
        // resulting win, loss, emotion coins, damage and reuse through the native paths.
        [HarmonyPatch(typeof(BattleParryingManager), "GetDecisionResult")]
        private static class Patch_Decision
        {
            private static void Postfix(Team teamA, Team teamB, ref Decision __result) =>
                __result = Resolve(teamA.playingCard.currentBehavior, teamB.playingCard.currentBehavior, __result);
        }

        [HarmonyPatch(typeof(BattleParryingManager), "ActionPhaseDfnVSDfn")]
        private static class Patch_EvasionWin
        {
            private static void Prefix(Team ____currentWinnerTeam, Team ____currentLoserTeam)
            {
                var winner = ____currentWinnerTeam.playingCard;
                var loser = ____currentLoserTeam.playingCard;
                var die = winner.currentBehavior;
                var opponent = loser.currentBehavior;
                // Evasion against evasion always draws in vanilla. Follow its normal
                // defensive win against a Block; native handling still owns counter reuse.
                if (die?.behaviourInCard?.Detail == BehaviourDetail.Evasion &&
                    opponent?.behaviourInCard?.Detail == BehaviourDetail.Evasion &&
                    WinsAutomatically(die, opponent))
                {
                    winner.owner.breakDetail.OnRecoverBreakByEvaision(die.DiceResultValue);
                    winner.OnWinParryingDefense();
                    loser.OnLoseParrying();
                }
            }
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.GiveDeflectDamage))]
        private static class Patch_DeflectDamage
        {
            // A low winning Block can produce a negative rebound. Clamp after the
            // vanilla die and passive modifiers, before recording or dealing damage.
            private static int ClampRebound(int damage, BattleDiceBehavior block, BattleDiceBehavior opponent) =>
                damage < 0 && block.DiceResultValue < opponent.DiceResultValue &&
                WinsAutomatically(block, opponent) ? 0 : damage;

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var bonus = AccessTools.Method(typeof(BattleUnitModel), nameof(BattleUnitModel.GetTakenGuardBreakDamageAdder));
                var clamp = AccessTools.Method(typeof(Patch_DeflectDamage), nameof(ClampRebound));
                bool afterBonus = false;
                foreach (var instruction in instructions)
                {
                    yield return instruction;
                    if (afterBonus && instruction.opcode == OpCodes.Add)
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Ldarg_1);
                        yield return new CodeInstruction(OpCodes.Call, clamp);
                    }
                    afterBonus = instruction.Calls(bonus);
                }
            }
        }
    }
}
