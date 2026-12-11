using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;
using Card = BattlePlayingCardDataInUnitModel;
using Team = BattleParryingManager.ParryingTeam;

namespace BEPKeywordSet
{
    internal static partial class GroupCombat_Battle
    {
        internal sealed class Lane
        {
            internal Card Group;
            internal BattleUnitModel Target;
            internal int TargetSlot;
            internal Card Page;
            internal BattleCardTotalResult Log;
            internal BattleCardTotalResult GroupLog;
            private readonly Dictionary<BattleCardBehaviourResult, int> beats = new Dictionary<BattleCardBehaviourResult, int>();

            internal BattleCardBehaviourResult GetResult(BattleCardBehaviourResult mainBeat) =>
                mainBeat != null && beats.TryGetValue(mainBeat, out var i) ? Log.BehaviourResultList[i] : null;

            internal BattleCardBehaviourResult GetGroupResult(BattleCardBehaviourResult mainBeat) =>
                mainBeat != null && beats.TryGetValue(mainBeat, out var i) ? GroupLog.BehaviourResultList[i] : null;

            internal void Bind(BattleCardBehaviourResult first, BattleCardBehaviourResult second)
            {
                int index = Log.BehaviourResultList.Count - 1;
                beats[first] = index;
                beats[second] = index;
            }
        }

        private static readonly ConditionalWeakTable<BattleCardTotalResult, List<Lane>> Playback =
            new ConditionalWeakTable<BattleCardTotalResult, List<Lane>>();
        private static readonly List<Lane> Empty = new List<Lane>();

        internal static List<Lane> GetPlayback(BattleCardTotalResult mainLog) =>
            mainLog != null && Playback.TryGetValue(mainLog, out var lanes) ? lanes : Empty;

        // A real speed-die page advances once per beat even when it opposes several pages.
        private sealed class Fighter
        {
            internal readonly BattleUnitModel Unit;
            internal readonly Card Action;
            internal bool EmptyPage;
            private BattleDiceBehavior selectedDie;
            private BattleDiceBehavior rolledDie;
            private int finalRoll, vanillaRoll, rollGuardReduction;
            private bool rollBlocked, selectionLocked, rollAttempted, rollsClosed;
            internal bool Used;
            internal bool AfterAction;
            internal bool ReuseAttack;
            internal bool ReuseEvade;
            private bool clashed;
            internal bool BankDefense;
            internal BattleCardTotalResult FirstLog;
            private Fighter firstOpponent;
            private BattleCardTotalResult beatLog;
            private BattleDiceBehavior opposedDie;
            private int firstTargetSlot;
            internal BattleDiceBehavior Die
            {
                get
                {
                    var die = Action.currentBehavior;
                    if (EmptyPage || die == null || die.DiceDestroyed || !CanAct(Unit) || Action.isDestroyed) return null;
                    if (selectionLocked && die != selectedDie) return null;
                    if (rollsClosed && (rollAttempted || die.Type == BehaviourType.Atk) && die != rolledDie) return null;
                    return die;
                }
            }

            internal Fighter(BattleUnitModel unit, Card card, BattleCardTotalResult log)
            {
                Unit = unit;
                EmptyPage = card == null;
                Action = card ?? new Card { owner = unit };
                FirstLog = log;
            }

            internal void BeginBeat()
            {
                Used = AfterAction = ReuseAttack = ReuseEvade = clashed = BankDefense = false;
                rolledDie = null;
                rollAttempted = false;
                firstOpponent = null;
            }

            internal void SelectDie()
            {
                selectedDie = Die;
                selectionLocked = true;
            }

            internal void CloseRolls() => rollsClosed = true;
            internal void EndBeat()
            {
                selectionLocked = rollsClosed = false;
                selectedDie = rolledDie = null;
            }

            internal void SkipUnavailableDice()
            {
                if (EmptyPage || Action.isDestroyed || !CanAct(Unit)) return;
                while (Action.currentBehavior?.DiceDestroyed == true ||
                    Action.currentBehavior == null && Action.cardBehaviorQueue.Count > 0)
                    Action.NextDice();
            }

            internal void Roll(BattleDiceBehavior opponent)
            {
                var die = Die;
                if (die == null || rollAttempted) return;
                rollAttempted = true;
                die.BeforeRollDice(opponent);
                if (Die != die) return;
                die.RollDice();
                if (Die != die) return;
                die.UpdateDiceFinalValue();
                if (Die != die) return;
                rolledDie = die;
                finalRoll = die.DiceResultValue;
                vanillaRoll = die.DiceVanillaValue;
                rollGuardReduction = (int)GuardReduction.GetValue(die);
                rollBlocked = die.IsBlocked;
            }

            internal void ApplyRoll(Team team)
            {
                var die = team.playingCard.currentBehavior;
                team.diceValue = 0;
                if (die == null || die != rolledDie) return;
                team.diceValue = finalRoll;
                DieVanilla.SetValue(die, vanillaRoll);
                DieFinal.SetValue(die, finalRoll);
                die.SetDamageRedution(rollGuardReduction);
                die.SetBlocked(rollBlocked);
            }

            internal void UsedAgainst(Fighter other, BattleCardTotalResult log, BattleDiceBehavior die, bool afterAction)
            {
                if (firstOpponent == null || !AfterAction && afterAction)
                {
                    firstOpponent = other;
                    beatLog = log;
                    opposedDie = other.Action.currentBehavior;
                    firstTargetSlot = Action.targetSlotOrder;
                }
                Used = true;
                clashed |= other.Action.currentBehavior != null;
                AfterAction |= afterAction;
                ReuseAttack |= die.isBonusAttack;
                ReuseEvade |= die.isBonusEvasion;
            }

            internal void Advance()
            {
                var die = Action.currentBehavior;
                if (!Used || die == null || die != selectedDie || EmptyPage) return;
                Unit.battleCardResultLog = beatLog;
                Unit.currentDiceAction = Action;
                die.isBonusAttack = ReuseAttack;
                die.isBonusEvasion = ReuseEvade;
                if (AfterAction)
                {
                    var target = Action.target;
                    int slot = Action.targetSlotOrder;
                    Action.target = firstOpponent.Unit;
                    Action.targetSlotOrder = firstTargetSlot;
                    OpponentDie.SetValue(die, opposedDie);
                    try { Action.AfterAction(); }
                    finally { Action.target = target; Action.targetSlotOrder = slot; }
                }
                if (BankDefense && !clashed && !die.DiceDestroyed)
                    Unit.cardSlotDetail.keepCard.AddBehaviour(Action.card, die);
                if ((!die.isBonusAttack && !die.isBonusEvasion) || die.forbiddenBonusDice || die.DiceDestroyed)
                    Action.NextDice();
            }
        }

        private sealed class Pair
        {
            internal readonly Fighter Left;
            internal readonly Fighter Right;
            internal readonly BattleCardTotalResult LeftLog;
            internal readonly BattleCardTotalResult RightLog;
            internal readonly Lane Lane;
            internal readonly BattleParryingManager Manager;
            internal readonly Team LeftTeam;
            internal readonly Team RightTeam;
            internal bool HasRows;
            internal bool Played;
            internal bool Prepared;
            internal bool LeftStartedOneSide, RightStartedOneSide;
            private bool recordRoll;
            internal bool Connected => !Left.Unit.IsDead() && !Left.Unit.IsExtinction() && !Right.Unit.IsDead() && !Right.Unit.IsExtinction();
            internal bool CanPlay => Connected && (Left.Die != null && (!Left.Action.isKeepedCard || Right.Die != null) ||
                Right.Die != null && (!Right.Action.isKeepedCard || Left.Die != null));

            internal Pair(Fighter left, Fighter right, BattleCardTotalResult leftLog, BattleCardTotalResult rightLog, Lane lane = null)
            {
                Left = left;
                Right = right;
                LeftLog = leftLog;
                RightLog = rightLog;
                Lane = lane;
                Manager = new BattleParryingManager();
                bool enemyFirst = left.Unit.faction == Faction.Enemy;
                LeftTeam = new Team { unit = left.Unit, playingCard = left.Action, isKeepedCard = left.Action.isKeepedCard };
                RightTeam = new Team { unit = right.Unit, playingCard = right.Action, isKeepedCard = right.Action.isKeepedCard };
                LeftTeam.SetOpponent(RightTeam);
                RightTeam.SetOpponent(LeftTeam);
                EnemyTeam.SetValue(Manager, enemyFirst ? LeftTeam : RightTeam);
                LibrarianTeam.SetValue(Manager, enemyFirst ? RightTeam : LeftTeam);
                EnemyLog.SetValue(Manager, enemyFirst ? leftLog : rightLog);
                LibrarianLog.SetValue(Manager, enemyFirst ? rightLog : leftLog);
            }

            internal void NextRows()
            {
                if (HasRows)
                {
                    LeftLog.InitNextBehaviour();
                    RightLog.InitNextBehaviour();
                }
                HasRows = true;
                Played = false;
            }

            internal Fighter OpponentOf(Fighter f) => f == Left ? Right : f == Right ? Left : null;

            internal void BeforeRolls()
            {
                recordRoll = Prepared && CanPlay && (Left.Die?.Type == BehaviourType.Atk ||
                    Right.Die?.Type == BehaviourType.Atk || Left.Die != null && Right.Die != null);
                if (recordRoll) RecordRollAbilities(BeforeRollAbilities);
            }

            internal void AfterRolls()
            {
                if (recordRoll) RecordRollAbilities(AfterRollAbilities);
            }

            private void RecordRollAbilities(MethodInfo method)
            {
                method.Invoke(Manager, new object[] { Left.Unit, LeftLog });
                method.Invoke(Manager, new object[] { Right.Unit, RightLog });
            }

            internal void WithBindings(System.Action callback)
            {
                var l = new Binding(Left, Right, LeftLog, Lane == null ? Left.Action.targetSlotOrder : Lane.TargetSlot);
                var r = new Binding(Right, Left, RightLog, Lane == null ? Right.Action.targetSlotOrder : Left.Action.slotOrder);
                try { callback(); }
                finally
                {
                    r.Restore();
                    l.Restore();
                }
            }

            internal void BeginOneSide(HashSet<Card> starts)
            {
                if (!CanPlay) return;
                bool leftAttacks = Left.Die != null && Right.Die == null;
                bool rightAttacks = Right.Die != null && Left.Die == null;
                if (!(leftAttacks && !LeftStartedOneSide) && !(rightAttacks && !RightStartedOneSide)) return;
                var attacker = leftAttacks ? Left : Right;
                var victim = leftAttacks ? Right : Left;
                if (attacker.Die.Type != BehaviourType.Atk) return;
                if (leftAttacks) LeftStartedOneSide = true;
                else RightStartedOneSide = true;
                WithBindings(() =>
                {
                    if (starts.Add(attacker.Action))
                    {
                        attacker.Action.OnStartOneSideAction();
                        attacker.Unit.OnStartOneSideAction(attacker.Action);
                    }
                    victim.Unit.OnStartTargetedOneSide(attacker.Action);
                });
            }

            internal void Resolve()
            {
                if (!CanPlay) return;
                WithBindings(() =>
                {
                    if (LeftLog.playingCard != null) LeftLog.SetBehaviourDiceResultUI(CompareBehaviourUIType.Start);
                    if (RightLog.playingCard != null) RightLog.SetBehaviourDiceResultUI(CompareBehaviourUIType.Start);
                    Left.ApplyRoll(LeftTeam);
                    Right.ApplyRoll(RightTeam);
                    if (Right.Action.currentBehavior == null) ResolveAttack(Left, Right, LeftLog, RightLog);
                    else if (Left.Action.currentBehavior == null) ResolveAttack(Right, Left, RightLog, LeftLog);
                    else
                    {
                        resolving = this;
                        try { Decide.Invoke(Manager, null); }
                        finally { resolving = null; }
                    }
                    Played = true;
                });
            }

            private static void ResolveAttack(Fighter attacker, Fighter victim, BattleCardTotalResult attackLog, BattleCardTotalResult victimLog)
            {
                var die = attacker.Action.currentBehavior;
                var oneSide = new BattleOneSidePlayManager { attacker = attacker.Unit, victim = victim.Unit };
                die.isBonusAttack = false;
                die.isBonusEvasion = false;
                if (die.Type == BehaviourType.Atk) die.GiveDamage(victim.Unit);
                else if (die.Type == BehaviourType.Def) attacker.BankDefense = true;
                attacker.UsedAgainst(victim, attackLog, die, die.Type == BehaviourType.Atk);
                WriteAttack.Invoke(oneSide, new object[] { die, null, attackLog, attacker.Action.currentBehaviorUI });
                WriteAttack.Invoke(oneSide, new object[] { null, die, victimLog, null });
            }

            internal void Record()
            {
                Record(Left, Right, LeftTeam, RightTeam, LeftLog);
                Record(Right, Left, RightTeam, LeftTeam, RightLog);
            }

            private void Record(Fighter fighter, Fighter other, Team team, Team opponent, BattleCardTotalResult log)
            {
                var die = team.playingCard.currentBehavior;
                if (die != null)
                {
                    fighter.UsedAgainst(other, log, die, true);
                }
                WriteResult.Invoke(Manager, new object[] { team, opponent, log });
                if (log.playingCard != null) log.SetBehaviourDiceResultUI(CompareBehaviourUIType.Start);
            }
        }

        // Damage and scripted callbacks inspect the page's target, current action, target die and result log.
        // Bind the pair only while it resolves, so a block or hit in one pair cannot leak into the next.
        private struct Binding
        {
            private readonly Fighter fighter;
            private readonly BattleUnitModel oldTarget;
            private readonly int oldSlot;
            private readonly Card oldAction;
            private readonly BattleCardTotalResult oldLog;
            private readonly BattleDiceBehavior oldDie, oldUI, oldOpponent, boundDie, boundUI;
            private readonly int reduction;
            private readonly bool blocked;

            internal Binding(Fighter self, Fighter other, BattleCardTotalResult log, int targetSlot)
            {
                fighter = self;
                var card = self.Action;
                oldTarget = card.target;
                oldSlot = card.targetSlotOrder;
                oldLog = self.Unit.battleCardResultLog;
                oldAction = self.Unit.currentDiceAction;
                oldDie = card.currentBehavior;
                oldUI = card.currentBehaviorUI;
                oldOpponent = oldDie?.TargetDice;
                reduction = oldDie == null ? 0 : (int)GuardReduction.GetValue(oldDie);
                blocked = oldDie != null && oldDie.IsBlocked;
                card.target = other.Unit;
                card.targetSlotOrder = targetSlot;
                card.currentBehavior = self.Die;
                if (card.currentBehavior == null) card.currentBehaviorUI = null;
                boundDie = card.currentBehavior;
                boundUI = card.currentBehaviorUI;
                if (!self.EmptyPage) self.Unit.currentDiceAction = card;
                self.Unit.battleCardResultLog = log;
                if (card.currentBehavior != null)
                {
                    card.currentBehavior.SetDamageRedution(0);
                    card.currentBehavior.SetBlocked(false);
                    OpponentDie.SetValue(card.currentBehavior, other.Die);
                }
            }

            internal void Restore()
            {
                var card = fighter.Action;
                card.target = oldTarget;
                card.targetSlotOrder = oldSlot;
                // Only undo our temporary mask. A roll callback may have replaced or
                // removed the die; that change belongs to the actual page's next beat.
                if (card.currentBehavior == boundDie)
                {
                    card.currentBehavior = oldDie;
                    if (card.currentBehaviorUI == boundUI) card.currentBehaviorUI = oldUI;
                }
                else if (card.currentBehaviorUI == boundUI && boundUI == boundDie)
                    card.currentBehaviorUI = card.currentBehavior;
                fighter.Unit.battleCardResultLog = oldLog;
                fighter.Unit.currentDiceAction = oldAction;
                if (oldDie == null) return;
                oldDie.SetDamageRedution(reduction);
                oldDie.SetBlocked(blocked);
                OpponentDie.SetValue(oldDie, oldOpponent);
            }
        }

        private static Pair resolving;
        private static readonly FieldInfo EnemyTeam = AccessTools.Field(typeof(BattleParryingManager), "_teamEnemy");
        private static readonly FieldInfo LibrarianTeam = AccessTools.Field(typeof(BattleParryingManager), "_teamLibrarian");
        private static readonly FieldInfo EnemyLog = AccessTools.Field(typeof(BattleParryingManager), "_enemyCardBehavioursResult");
        private static readonly FieldInfo LibrarianLog = AccessTools.Field(typeof(BattleParryingManager), "_librarianCardBehavioursResult");
        private static readonly FieldInfo GuardReduction = AccessTools.Field(typeof(BattleDiceBehavior), "_damageReductionByGuard");
        private static readonly FieldInfo OpponentDie = AccessTools.Field(typeof(BattleDiceBehavior), "_targetDice");
        private static readonly FieldInfo DieFinal = AccessTools.Field(typeof(BattleDiceBehavior), "_diceFinalResultValue");
        private static readonly FieldInfo DieVanilla = AccessTools.Field(typeof(BattleDiceBehavior), "_diceResultValue");
        private static readonly MethodInfo Decide = AccessTools.Method(typeof(BattleParryingManager), "Decision");
        private static readonly MethodInfo WriteResult = AccessTools.Method(typeof(BattleParryingManager), "SetBehaviourResultData");
        private static readonly MethodInfo WriteAttack = AccessTools.Method(typeof(BattleOneSidePlayManager), "SetBehaviourResultData");
        private static readonly MethodInfo BeforeRollAbilities = AccessTools.Method(typeof(BattleParryingManager), "SetAbilityDataBeforeRoll");
        private static readonly MethodInfo AfterRollAbilities = AccessTools.Method(typeof(BattleParryingManager), "SetAbilityDataAfterRoll");

        // Let the game's normal decision, emotion-coin, hit, block, evasion, ranged and clash callbacks
        // run. The outer group owns the roll and advancement of a die shared by multiple decisions.
        [HarmonyPatch(typeof(BattleParryingManager), "EndAction")]
        private static class Patch_StepEnd
        {
            private static bool Prefix(BattleParryingManager __instance)
            {
                if (resolving?.Manager != __instance) return true;
                resolving.Record();
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleParryingManager), "RollDice")]
        private static class Patch_FixedRoll
        {
            private static bool Prefix(BattleParryingManager __instance)
            {
                if (resolving?.Manager != __instance) return true;
                resolving.Left.ApplyRoll(resolving.LeftTeam);
                resolving.Right.ApplyRoll(resolving.RightTeam);
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleKeepedCardDataInUnitModel), nameof(BattleKeepedCardDataInUnitModel.AddBehaviour))]
        private static class Patch_UnopposedGuard
        {
            private static bool Prefix(BattleDiceBehavior behaviour)
            {
                if (resolving == null) return true;
                var fighter = resolving.Left.Action.currentBehavior == behaviour ? resolving.Left : resolving.Right;
                if (fighter.Action.currentBehavior != behaviour) return true;
                fighter.BankDefense = true;
                return false;
            }
        }
    }
}
