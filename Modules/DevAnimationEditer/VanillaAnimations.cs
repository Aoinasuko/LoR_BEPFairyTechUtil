using System;
using System.Collections.Generic;
using System.Linq;
using LOR_DiceSystem;
using Move = RencounterManager.MovingAction;
using Side = RencounterManager.ActionAfterBehaviour;

namespace BEPFTU.DevAnimationEditer
{
    internal static class VanillaAnimations
    {
        internal static List<VanillaAnimation> List()
        {
            var result = new List<VanillaAnimation>();
            var pages = ItemXmlDataList.instance.GetCardList();
            if (pages == null) return result;

            foreach (var page in pages)
            {
                if (page?.DiceBehaviourList == null || page.Spec == null || LorId.IsModId(page.workshopID)) continue;
                var range = page.Spec.Ranged;
                if (range != CardRange.Near && range != CardRange.Far &&
                    range != CardRange.FarArea && range != CardRange.FarAreaEach) continue;

                for (int i = 0; i < page.DiceBehaviourList.Count; ++i)
                {
                    var die = page.DiceBehaviourList[i];
                    if (die == null || die.Type == BehaviourType.Def) continue;
                    if (die.Detail != BehaviourDetail.Slash && die.Detail != BehaviourDetail.Penetrate &&
                        die.Detail != BehaviourDetail.Hit) continue;
                    result.Add(new VanillaAnimation(page, i));
                }
            }
            return result.OrderBy(entry => entry.IsPartial).ThenBy(entry => entry.Script.Length == 0)
                .ThenBy(entry => entry.CardId).ThenBy(entry => entry.Die).ToList();
        }
    }

    internal sealed class VanillaAnimation
    {
        // Only these game implementations build attack steps from isolated result data.
        // Never resolve arbitrary ActionScript names: many scripts mutate live units,
        // spawn effects, or advance battle state even before playback begins.
        internal static readonly IReadOnlyDictionary<string, Type> Scripts = new[]
        {
            typeof(BehaviourAction_borderof4),
            typeof(BehaviourAction_dawnAction),
            typeof(BehaviourAction_cryingchild_chestlaser),
            typeof(BehaviourAction_cryingchild_restriction),
            typeof(BehaviourAction_BlackSilence_LongSword),
            typeof(BehaviourAction_BlackSilence_Gauntlet1),
            typeof(BehaviourAction_BlackSilence_Gauntlet2),
            typeof(BehaviourAction_BlackSilence_ShortSword),
            typeof(BehaviourAction_BlackSilence_DualWield1),
            typeof(BehaviourAction_BlackSilence_DualWield2),
            typeof(BehaviourAction_argaliaDawnAction),
            typeof(BehaviourAction_Bayyard_BreakOnePoint),
            typeof(BehaviourAction_Bayyard_BreakTwoPoint),
            typeof(BehaviourAction_AwlOfNight_Stiletto),
            typeof(BehaviourAction_Binah_Chain),
            typeof(BehaviourAction_Binah_Lock),
            typeof(BehaviourAction_Binah_Chain_Up),
            typeof(BehaviourAction_Binah_Lock_Up),
            typeof(BehaviourAction_Final_ApcBird_Laser),
            typeof(BehaviourAction_Final_ApcBird_Punishment),
            typeof(BehaviourAction_hodfinal_redshoes_s1),
            typeof(BehaviourAction_hodfinal_redshoes_s2),
            typeof(BehaviourAction_hodfinal_redshoes_s3),
            typeof(BehaviourAction_hodfinal_redshoes_s4),
            typeof(BehaviourAction_Apostle_StaffFarAtk),
            typeof(BehaviourAction_finalheart_piercingAtk),
            typeof(BehaviourAction_teddyEgo),
            typeof(BehaviourAction_yesodboss_freischutz_faratk),
            typeof(BehaviourAction_RCorp_ReinDeerFarAtk),
            typeof(BehaviourAction_Roland2FarAtk),
            typeof(BehaviourAction_Roland2FarAtk_SecondDamaged),
            typeof(BehaviourAction_Roland2SmokeDamaged),
            typeof(BehaviourAction_Roland2Enemy_Tentacle),
            typeof(BehaviourAction_theclaw_strongpiercingAtk),
            typeof(BehaviourAction_thehead_faratk1),
            typeof(BehaviourAction_thehead_faratk2),
            typeof(BehaviourAction_thehead_faratk3),
            typeof(BehaviourAction_Yan_TypingAtk),
            typeof(BehaviourAction_Oswald_FireRing),
            typeof(BehaviourAction_Oswald_StrongVert),
            typeof(BehaviourAction_philip_restriction),
            typeof(BehaviourAction_TwistPhilip_BurnAtk),
            typeof(BehaviourAction_twistphilip_restriction),
            typeof(BehaviourAction_angela_super_queenbee),
        }.ToDictionary(type => type.Name.Substring("BehaviourAction_".Length), StringComparer.Ordinal);

        private readonly DiceBehaviour source;
        private readonly CardRange range;
        private readonly Type scriptType;
        internal int CardId { get; }
        internal string PageName { get; }
        internal int Die { get; }
        internal AttackKind Kind => range == CardRange.FarArea ? AttackKind.Mass :
            range == CardRange.FarAreaEach ? AttackKind.MassEach :
            range == CardRange.Far ? AttackKind.Ranged : AttackKind.Single;
        internal string Script => source.ActionScript ?? "";
        internal string Label { get; }
        internal bool IsPartial => Script.Length > 0 && scriptType == null;

        internal VanillaAnimation(DiceCardXmlInfo page, int index)
        {
            CardId = page._id;
            PageName = page.Name;
            Die = index + 1;
            source = page.DiceBehaviourList[index].Copy();
            range = page.Spec.Ranged;
            if ((Kind == AttackKind.Single || Kind == AttackKind.Ranged) && source.Type == BehaviourType.Atk && (Script != "borderof4" || source.Dice >= 4))
                Scripts.TryGetValue(Script, out scriptType);

            var detail = Script.Length > 0 ? Script : source.EffectRes;
            var prefix = Kind == AttackKind.Single ? "" : $"[{range}] ";
            Label = $"{prefix}{(IsPartial ? "[Motion] " : "")}{CardId} #{Die}  {PageName}  {source.Detail}  {detail}".TrimEnd();
        }

        internal List<AnimationStep> Import()
        {
            var pose = MotionConverter.MotionToAction(source.MotionDetail);
            if (Kind == AttackKind.Mass || Kind == AttackKind.MassEach) return AreaAttack(pose);
            var moves = scriptType == null ? BasicAttack(pose) : ScriptedAttack(pose);
            if (moves == null || moves.Count == 0)
                throw new InvalidOperationException("No attack steps returned by " + Script);

            // An untimed vanilla movement prints the effect and damage at the start.
            // A scripted sequence can instead have several visuals and a later hit.
            bool implicitHit = !moves.Exists(move => move.IsExistEffectTiming());
            var steps = new List<AnimationStep>(moves.Count);
            bool hit = false;
            foreach (var move in moves)
            {
                bool start = implicitHit && steps.Count == 0;
                var visual = start ? EffectTiming.PRE : Timing(move.atkEffectTiming);
                var impact = start ? EffectTiming.PRE : Timing(move.damagedEffectTiming);
                steps.Add(new AnimationStep
                {
                    Pose = move.actionDetail, Move = move.moveState, Distance = move.dstRatio,
                    Speed = move.speed, Duration = move.delay, Turn = move.updateDirectionAfterAction,
                    VisualTiming = visual, Timing = hit ? EffectTiming.NONE : impact,
                    Effect = string.IsNullOrEmpty(move.customEffectRes) ? source.EffectRes ?? "" : move.customEffectRes
                });
                hit |= impact != EffectTiming.NONE;
            }
            if (!hit) throw new InvalidOperationException("Missing attack timing in " + Script);
            return steps;
        }

        private static EffectTiming Timing(EffectTiming value)
        {
            return value == EffectTiming.PRE || value == EffectTiming.POST ? value : EffectTiming.NONE;
        }

        private List<AnimationStep> AreaAttack(ActionDetail pose)
        {
            // Both ranges share the manager's default windup and recovery. An
            // area script's SetFarAreaAtkEffect needs live units, so keep only
            // the page's motion and effect reference for these [Motion] entries.
            return new List<AnimationStep>
            {
                new AnimationStep { Pose = pose, Duration = 1f },
                new AnimationStep
                {
                    Pose = pose, Duration = .5f, Timing = EffectTiming.PRE,
                    VisualTiming = string.IsNullOrEmpty(source.EffectRes) ? EffectTiming.NONE : EffectTiming.PRE,
                    Effect = source.EffectRes ?? ""
                }
            };
        }

        private List<Move> BasicAttack(ActionDetail pose)
        {
            // Use the ordinary winning motion with no damage-dependent displacement.
            // RencounterManager's live singleton is unavailable outside a reception.
            var moves = new List<Move>();
            if (range == CardRange.Near) moves.Add(new Move(pose, CharMoveState.MoveForward));
            moves.Add(new Move(pose, CharMoveState.Stop));
            return moves;
        }

        private List<Move> ScriptedAttack(ActionDetail pose)
        {
            // Import the maximum-roll win against a non-ranged target. Both sides and
            // the raw die are fresh copies, with no links to units or live page data.
            var data = new DiceBehaviourResultData
            {
                result = Result.Win, actionType = ActionType.Atk, actionDetail = pose,
                behaviourDetail = source.Detail, range = range
            };
            var self = new Side
            {
                result = Result.Win, data = data, infoList = new List<Move>(),
                behaviourResultData = new BattleCardBehaviourResult
                {
                    behaviourRawData = source.Copy(), diceBehaviourResult = data,
                    vanillaDiceValue = source.Dice, resultDiceMax = source.Dice, resultDiceValue = source.Dice
                }
            };
            var target = new Side
            {
                result = Result.Lose, infoList = new List<Move>(),
                behaviourResultData = new BattleCardBehaviourResult()
            };
            var script = (BehaviourActionBase)Activator.CreateInstance(scriptType);
            return script.GetMovingAction(ref self, ref target);
        }
    }
}
