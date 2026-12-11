using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LOR_DiceSystem;
using Card = BattlePlayingCardDataInUnitModel;
using Team = BattleParryingManager.ParryingTeam;

namespace BEPKeywordSet
{
    internal static partial class GroupCombat_Battle
    {
        private static readonly MethodInfo EndClash = AccessTools.Method(typeof(BattleParryingManager), "EndParrying");
        private static readonly MethodInfo EndAttack = AccessTools.Method(typeof(BattleOneSidePlayManager), "EndCardAction");
        private static readonly MethodInfo RemoveUsed = AccessTools.Method(typeof(StageController), "RemoveUsedCardData");

        private sealed class Encounter
        {
            private readonly StageController stage = Singleton<StageController>.Instance;
            private readonly List<Fighter> fighters = new List<Fighter>();
            private readonly List<Pair> pairs = new List<Pair>();
            private readonly List<Lane> lanes = new List<Lane>();
            private readonly List<Fighter> groupUsers = new List<Fighter>();
            private readonly HashSet<Card> clashStarts = new HashSet<Card>();
            private readonly HashSet<Card> unopposedStarts = new HashSet<Card>();
            private readonly Pair main;

            internal Encounter(Card left, Card right, BattleUnitModel target, BattleCardTotalResult leftLog, BattleCardTotalResult rightLog)
            {
                var first = new Fighter(left.owner, left, leftLog);
                var second = new Fighter(target, right, rightLog);
                if (right == null)
                {
                    second.Action.slotOrder = left.targetSlotOrder;
                    unopposedStarts.Add(left);
                }
                else
                {
                    clashStarts.Add(left);
                    clashStarts.Add(right);
                }
                main = new Pair(first, second, leftLog, rightLog);
                main.LeftStartedOneSide = right == null;
                pairs.Add(main);
                fighters.Add(first);
                fighters.Add(second);
            }

            internal bool Play()
            {
                for (int i = 0; i < fighters.Count; i++)
                {
                    var group = fighters[i];
                    if (!Groups.TryGetValue(group.Action, out var targets)) continue;
                    Groups.Remove(group.Action);
                    if (!CanAct(group.Unit) || group.Action.isDestroyed) continue;
                    foreach (var sub in targets)
                        if (sub.target != group.Action.target && HasSlot(sub.target, sub.targetSlotOrder))
                            AddLane(group, sub);
                }
                if (lanes.Count == 0) return false;
                Playback.Add(main.LeftLog, lanes);
                Playback.Add(main.RightLog, lanes);
                var mainLeftAction = main.Left.Unit.currentDiceAction;
                var mainRightAction = main.Right.Unit.currentDiceAction;
                try
                {
                    foreach (var pair in pairs)
                        if (pair.Lane != null) BeginLane(pair);
                    while (!stage.CheckRoundEnd())
                    {
                        foreach (var f in fighters) f.SkipUnavailableDice();
                        if (!pairs.Exists(p => p.CanPlay)) break;
                        ResolveBeat();
                    }
                    foreach (var pair in pairs)
                        if (pair.Lane != null) FinishLane(pair);
                }
                finally
                {
                    main.Left.Unit.battleCardResultLog = main.LeftLog;
                    main.Right.Unit.battleCardResultLog = main.RightLog;
                    main.Left.Unit.currentDiceAction = mainLeftAction;
                    main.Right.Unit.currentDiceAction = mainRightAction;
                }
                return true;
            }

            private void AddLane(Fighter group, Card.SubTarget sub)
            {
                var target = sub.target;
                var page = GetClashPage(group.Action, sub);
                if (page != null && !stage.GetAllCards().Contains(page)) page = null;
                if (page == null && CanAct(target))
                {
                    var keep = target.cardSlotDetail.keepCard;
                    page = keep.cardBehaviorQueue.Count > 0 ? keep : BattleFeatureHooks.CreateDefense(target, group.Unit);
                }
                if (pairs.Exists(p => (p.Left == group && p.Right.Unit == target && p.Right.Action == page) ||
                    (p.Right == group && p.Left.Unit == target && p.Left.Action == page))) return;
                var lane = new Lane
                {
                    Group = group.Action,
                    Target = target,
                    TargetSlot = sub.targetSlotOrder,
                    Page = page,
                    GroupLog = new BattleCardTotalResult(group.Action),
                    Log = new BattleCardTotalResult(page)
                };
                var other = page == null ? null : fighters.Find(f => f.Action == page);
                if (other == null)
                {
                    other = new Fighter(target, page, lane.Log);
                    fighters.Add(other);
                    if (page != null) AimAtGroup(page, group.Action);
                    else other.Action.slotOrder = sub.targetSlotOrder;
                }
                pairs.Add(new Pair(group, other, lane.GroupLog, lane.Log, lane));
                if (!groupUsers.Contains(group)) groupUsers.Add(group);
                lanes.Add(lane);
            }

            private void BeginLane(Pair pair)
            {
                var f = pair.Right;
                var page = f.Action;
                var group = pair.Left;
                pair.LeftLog.usedDiceList = group.FirstLog.usedDiceList;
                // Another Group Combat page can reference a speed die already participating.
                // Its rolls and use lifecycle are shared by both relationships.
                if (f.FirstLog != pair.RightLog)
                {
                    pair.RightLog.usedDiceList = f.FirstLog.usedDiceList;
                    return;
                }
                var groupTarget = group.Action.target;
                var groupSlot = group.Action.targetSlotOrder;
                var groupLog = group.Unit.battleCardResultLog;
                var groupAction = group.Unit.currentDiceAction;
                group.Action.target = f.Unit;
                group.Action.targetSlotOrder = pair.Lane.TargetSlot;
                group.Unit.currentDiceAction = group.Action;
                group.Unit.battleCardResultLog = pair.LeftLog;
                f.Unit.battleCardResultLog = pair.RightLog;
                try
                {
                    if (f.EmptyPage)
                    {
                        pair.LeftStartedOneSide = true;
                        if (unopposedStarts.Add(group.Action))
                        {
                            group.Action.OnStartOneSideAction();
                            group.Unit.OnStartOneSideAction(group.Action);
                        }
                        f.Unit.OnStartTargetedOneSide(group.Action);
                        return;
                    }
                    f.Unit.currentDiceAction = page;
                    f.Unit.turnState = BattleUnitTurnState.DOING_PARRYING;
                    BattleFeatureHooks.BeginClashCard?.Invoke(page, group.Action);
                    f.Unit.cardHistory.AddCardHistory(page, stage.RoundTurn);
                    page.OnUseCard_before();
                    f.Unit.OnUseCard(page);
                    f.Unit.OnStartCardAction(page);
                    if (clashStarts.Add(group.Action))
                    {
                        BattleFeatureHooks.BeginClashCard?.Invoke(group.Action, group.Action);
                        group.Action.OnStartParrying();
                        group.Unit.OnParryingStart(group.Action);
                    }
                    clashStarts.Add(page);
                    page.OnStartParrying();
                    f.Unit.OnParryingStart(page);
                    BattleFeatureHooks.OrderReserve?.Invoke(page);
                    pair.RightLog.usedDiceList = page.GetDiceBehaviorList();
                    page.NextDice();
                }
                finally
                {
                    group.Action.target = groupTarget;
                    group.Action.targetSlotOrder = groupSlot;
                    group.Unit.currentDiceAction = groupAction;
                    group.Unit.battleCardResultLog = groupLog;
                }
            }

            private void ResolveBeat()
            {
                foreach (var f in fighters) f.BeginBeat();
                // Open each participant's log row before any roll effect can write to it.
                foreach (var pair in pairs)
                {
                    pair.Prepared = pair == main || pair.CanPlay;
                    if (pair.Prepared) pair.NextRows();
                }
                foreach (var pair in pairs)
                    if (pair.Prepared) pair.BeginOneSide(unopposedStarts);
                foreach (var f in fighters) f.SelectDie();
                foreach (var pair in pairs) pair.BeforeRolls();

                // A roll targets the main opposing die when present, otherwise the first
                // secondary die still contesting this page. All comparisons follow these rolls.
                foreach (var user in groupUsers) RollParticipant(user);
                foreach (var f in fighters)
                    if (!groupUsers.Contains(f)) RollParticipant(f);
                foreach (var f in fighters) f.CloseRolls();
                foreach (var pair in pairs) pair.AfterRolls();

                foreach (var pair in pairs)
                {
                    if (!pair.Prepared) continue;
                    pair.Resolve();
                    Snapshot(pair.Left.Unit, pair.LeftLog);
                    Snapshot(pair.Right.Unit, pair.RightLog);
                    pair.Lane?.Bind(main.LeftLog.CurbehaviourResult, main.RightLog.CurbehaviourResult);
                }
                foreach (var f in fighters) f.Advance();
                foreach (var f in fighters) f.EndBeat();
                // Secondary hits may have damaged the page user after the main result was recorded.
                Snapshot(main.Left.Unit, main.LeftLog);
                Snapshot(main.Right.Unit, main.RightLog);
                if (!main.Played)
                {
                    ContinueDisplay(main.Left, main.LeftLog);
                    ContinueDisplay(main.Right, main.RightLog);
                }
                // A defense without a main opponent can still be rolling against live secondary dice.
                // Rencounter skips both units if either of the primary result rows is marked skip.
                if (lanes.Exists(lane => lane.GetResult(main.LeftLog.CurbehaviourResult) != null))
                {
                    main.LeftLog.CurbehaviourResult.diceBehaviourResult.skip = false;
                    main.RightLog.CurbehaviourResult.diceBehaviourResult.skip = false;
                }
            }

            private void RollParticipant(Fighter fighter)
            {
                var die = fighter.Die;
                if (die == null) return;
                Pair first = null;
                foreach (var pair in pairs)
                {
                    var opponent = pair.OpponentOf(fighter);
                    if (opponent == null || !pair.Prepared || !pair.CanPlay) continue;
                    if (opponent.Die != null)
                    {
                        first = pair;
                        break;
                    }
                    if (first == null && die.Type == BehaviourType.Atk) first = pair;
                }
                if (first != null) first.WithBindings(() => fighter.Roll(first.OpponentOf(fighter).Die));
            }

            private void ContinueDisplay(Fighter fighter, BattleCardTotalResult log)
            {
                // When the main opponent dies first, keep showing the user's real roll as
                // the other opponents finish. The lane retains ownership of its hit events.
                foreach (var lane in lanes)
                {
                    var result = lane.Group == fighter.Action ? lane.GetGroupResult(log.CurbehaviourResult) :
                        lane.Page == fighter.Action ? lane.GetResult(log.CurbehaviourResult) : null;
                    if (result == null) continue;
                    log.SetBehaviour(result.behaviour);
                    log.SetVanillaDiceFace(result.vanillaDiceMin, result.vanillaDiceFace);
                    log.SetResultDiceFace(result.resultDiceMin, result.resultDiceMax);
                    log.SetVanillaDiceValue(result.vanillaDiceValue);
                    log.SetResultDiceValue(result.resultDiceValue);
                    log.SetBehaviourResult(result.diceBehaviourResult);
                    return;
                }
                log.SetBehaviour(null);
                log.SetVanillaDiceValue(-1);
                log.SetResultDiceValue(-1);
                log.SetBehaviourResult(new DiceBehaviourResultData
                {
                    result = Result.Draw, actionType = ActionType.None, actionDetail = ActionDetail.Default
                });
            }

            private static void Snapshot(BattleUnitModel unit, BattleCardTotalResult log)
            {
                log.SetCurrentHp(unit.hp);
                log.SetCurrentBreakGauge(unit.breakDetail.breakGauge);
                log.SetCurrentBuf(unit.bufListDetail.GetBufUIDataList());
            }

            private void FinishLane(Pair pair)
            {
                var f = pair.Right;
                if (f.FirstLog != pair.RightLog) return;
                var page = f.Action;
                f.Unit.battleCardResultLog = pair.RightLog;
                if (f.EmptyPage)
                {
                    f.Unit.OnEndOnSideActionVictim_Before(pair.Left.Action);
                    return;
                }
                f.Unit.currentDiceAction = page;
                if (page.isKeepedCard && !f.Unit.IsDead() && page.currentBehavior != null)
                {
                    if (page.currentBehavior.isUsed) page.currentBehavior = null;
                    else page.AddCurBehaviorToQueueFirst();
                }
                f.Unit.OnEndParrying_Before(page);
                RemoveUsed.Invoke(stage, new object[] { page });
                f.Unit.OnEndParrying();
                f.Unit.turnState = f.Unit.IsBreakLifeZero() ? BattleUnitTurnState.BREAK : BattleUnitTurnState.DONE_ACTION;
            }
        }

        private static bool HasGroup(Card left, Card right) =>
            (left != null && Groups.ContainsKey(left)) || (right != null && Groups.ContainsKey(right));

        private static bool PlayClash(Team enemy, Team librarian, BattleCardTotalResult enemyLog, BattleCardTotalResult librarianLog)
        {
            var a = enemy.playingCard;
            var b = librarian.playingCard;
            return HasGroup(a, b) && new Encounter(a, b, b.owner, enemyLog, librarianLog).Play();
        }

        private static bool PlayAttack(Card source, BattleUnitModel victim, BattleCardTotalResult sourceLog, BattleCardTotalResult victimLog) =>
            HasGroup(source, null) && new Encounter(source, null, victim, sourceLog, victimLog).Play();

        [HarmonyPatch(typeof(BattleParryingManager), "FirstApproachPhase")]
        private static class Patch_Clash
        {
            private static bool Prefix(BattleParryingManager __instance, Team ____teamEnemy, Team ____teamLibrarian,
                BattleCardTotalResult ____enemyCardBehavioursResult, BattleCardTotalResult ____librarianCardBehavioursResult)
            {
                if (!PlayClash(____teamEnemy, ____teamLibrarian, ____enemyCardBehavioursResult, ____librarianCardBehavioursResult)) return true;
                EndClash.Invoke(__instance, null);
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleOneSidePlayManager), "PreDecision")]
        private static class Patch_OneSide
        {
            private static bool Prefix(BattleOneSidePlayManager __instance, Card ____playingCard,
                BattleCardTotalResult ____attackerCardBehavioursResult, BattleCardTotalResult ____victimCardBehavioursResult)
            {
                if (!PlayAttack(____playingCard, __instance.victim, ____attackerCardBehavioursResult, ____victimCardBehavioursResult)) return true;
                EndAttack.Invoke(__instance, null);
                return false;
            }
        }

        // An On Use effect can defeat the main target before either manager enters its first decision.
        // The other selected opponents still participate in that page use.
        [HarmonyPatch(typeof(BattleParryingManager), "EndParrying")]
        private static class Patch_EarlyClashEnd
        {
            private static void Prefix(Team ____teamEnemy, Team ____teamLibrarian,
                BattleCardTotalResult ____enemyCardBehavioursResult, BattleCardTotalResult ____librarianCardBehavioursResult) =>
                PlayClash(____teamEnemy, ____teamLibrarian, ____enemyCardBehavioursResult, ____librarianCardBehavioursResult);
        }

        [HarmonyPatch(typeof(BattleOneSidePlayManager), "EndCardAction")]
        private static class Patch_EarlyAttackEnd
        {
            private static void Prefix(BattleOneSidePlayManager __instance, Card ____playingCard,
                BattleCardTotalResult ____attackerCardBehavioursResult, BattleCardTotalResult ____victimCardBehavioursResult) =>
                PlayAttack(____playingCard, __instance.victim, ____attackerCardBehavioursResult, ____victimCardBehavioursResult);
        }
    }
}
