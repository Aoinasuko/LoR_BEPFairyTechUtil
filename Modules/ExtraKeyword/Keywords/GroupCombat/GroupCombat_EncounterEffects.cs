using System;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;

namespace BEPKeywordSet
{
    [HarmonyPatch]
    internal static class GroupCombat_EncounterEffects
    {
        // Visual callbacks can close over the playing page and read its target later.
        // Rebind the same two page targets and logs as combat resolution for this call.
        private struct PairTargets : IDisposable
        {
            private readonly GroupCombat_Battle.Lane lane;
            private readonly BattleUnitModel oldMain, oldOpponent;
            private readonly int oldMainSlot, oldOpponentSlot;
            private readonly BattleCardTotalResult oldGroupLog, oldTargetLog;

            internal PairTargets(GroupCombat_Battle.Lane lane)
            {
                this.lane = lane;
                oldMain = lane.Group.target;
                oldMainSlot = lane.Group.targetSlotOrder;
                oldOpponent = lane.Page?.target;
                oldOpponentSlot = lane.Page?.targetSlotOrder ?? 0;
                oldGroupLog = lane.Group.owner.battleCardResultLog;
                oldTargetLog = lane.Target.battleCardResultLog;
                lane.Group.target = lane.Target;
                lane.Group.targetSlotOrder = lane.TargetSlot;
                if (lane.Page != null)
                {
                    lane.Page.target = lane.Group.owner;
                    lane.Page.targetSlotOrder = lane.Group.slotOrder;
                }
                lane.Group.owner.battleCardResultLog = lane.GroupLog;
                lane.Target.battleCardResultLog = lane.Log;
            }

            public void Dispose()
            {
                lane.Group.target = oldMain;
                lane.Group.targetSlotOrder = oldMainSlot;
                if (lane.Page != null)
                {
                    lane.Page.target = oldOpponent;
                    lane.Page.targetSlotOrder = oldOpponentSlot;
                }
                lane.Group.owner.battleCardResultLog = oldGroupLog;
                lane.Target.battleCardResultLog = oldTargetLog;
            }
        }

        internal static void Invoke(GroupCombat_Battle.Lane lane, BattleCardBehaviourResult.BehaviourEvent callback)
        {
            if (callback != null)
                using (new PairTargets(lane)) callback();
        }

        private static readonly AccessTools.FieldRef<RencounterManager, BattleUnitView> Enemy =
            typeof(RencounterManager).FieldRefAccess<BattleUnitView>("_enemy");
        private static readonly AccessTools.FieldRef<RencounterManager, BattleUnitView> Librarian =
            typeof(RencounterManager).FieldRefAccess<BattleUnitView>("_librarian");
        private static readonly AccessTools.FieldRef<RencounterManager, BattleCardBehaviourResult> EnemyResult =
            typeof(RencounterManager).FieldRefAccess<BattleCardBehaviourResult>("_currentEnemyBehaviourResult");
        private static readonly AccessTools.FieldRef<RencounterManager, BattleCardBehaviourResult> LibrarianResult =
            typeof(RencounterManager).FieldRefAccess<BattleCardBehaviourResult>("_currentLibrarianBehaviourResult");

        // These synchronous native methods emit the actual page/skin effects, damage and
        // emotion text, blood, recovery, and ability callbacks for the supplied result pair.
        // Reverse patching also keeps the secondary hit out of the main beat's Harmony hooks.
        [HarmonyReversePatch, HarmonyPatch(typeof(RencounterManager), "PrintEffect")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PrintEffect(RencounterManager instance, bool printLibrarian, bool printEnemy,
            ActionDetail librarianActionDetail, ActionDetail enemyActionDetail, string liCustomRes, string enCustomRes,
            bool librarianAtkEffectEvent, bool enemyAtkEffectEvent, bool librarianPrintEffectForcely, bool enemyPrintEffectForcely)
            => throw new NotImplementedException();

        [HarmonyReversePatch, HarmonyPatch(typeof(RencounterManager), "PrintDamage")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PrintDamage(RencounterManager instance) => throw new NotImplementedException();

        [HarmonyReversePatch, HarmonyPatch(typeof(RencounterManager), "PrintRecovery")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PrintRecovery(RencounterManager instance) => throw new NotImplementedException();

        internal static void Play(RencounterManager manager, GroupCombat_Battle.Lane lane, BattleCardBehaviourResult sourceResult,
            BattleCardBehaviourResult targetResult)
        {
            var source = lane.Group.owner.view;
            var target = lane.Target.view;
            var enemy = Enemy(manager);
            var librarian = Librarian(manager);
            var enemyResult = EnemyResult(manager);
            var librarianResult = LibrarianResult(manager);
            bool playSound = manager.isPlayEffectSound, playDamage = manager.isPlayPrintDamage;
            bool sourceIsEnemy = source.model.faction == enemy.model.faction;
            var targets = new PairTargets(lane);
            try
            {
                Enemy(manager) = sourceIsEnemy ? source : target;
                Librarian(manager) = sourceIsEnemy ? target : source;
                EnemyResult(manager) = sourceIsEnemy ? sourceResult : targetResult;
                LibrarianResult(manager) = sourceIsEnemy ? targetResult : sourceResult;
                // Dice destruction animation belongs to the panel for that opponent.
                // Sounds, damage, and visual effects are still emitted by PrintEffect.
                manager.isPlayEffectSound = manager.isPlayPrintDamage = false;
                PrintEffect(manager, true, true, LibrarianResult(manager).diceBehaviourResult.actionDetail,
                    EnemyResult(manager).diceBehaviourResult.actionDetail, "", "", true, true, false, false);
                PrintRecovery(manager);
                PrintDamage(manager);
                sourceResult.afterActionEvent?.Invoke();
                targetResult.afterActionEvent?.Invoke();
                sourceResult.succeedAtkEvent?.Invoke();
                targetResult.succeedAtkEvent?.Invoke();
                sourceResult.takeDamageEvent?.Invoke();
                targetResult.takeDamageEvent?.Invoke();
            }
            finally
            {
                targets.Dispose();
                Enemy(manager) = enemy;
                Librarian(manager) = librarian;
                EnemyResult(manager) = enemyResult;
                LibrarianResult(manager) = librarianResult;
                manager.isPlayEffectSound = playSound;
                manager.isPlayPrintDamage = playDamage;
            }
        }
    }
}
