using System.Collections;
using System.Collections.Generic;
using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;

namespace BEPKeywordSet
{
    internal static class GroupCombat_Encounter
    {
        private sealed class Participant
        {
            internal GroupCombat_Battle.Lane Lane;
            internal BattleUnitView MainOpponent;
            internal BattleUnitView View => Lane.Target.view;
            internal Vector3 Origin, Offset;
            internal Vector3 ApproachStart, ContactOffset, ContactPosition;
            internal Direction OriginalDirection;
            internal ActionDetail OriginalMotion;
            internal BattleCardBehaviourResult Beat, SourceBeat;
            internal float HoldUntil;
            internal bool Rolled, Attacking, AtContact, Struck, Fell;
            internal BattleUnitView.SkinInfo OriginalSkin;
            internal bool OwnsView;
        }

        private static readonly List<Participant> Participants = new List<Participant>();
        private static bool started, ending, closing;
        private static readonly AccessTools.FieldRef<RencounterManager, bool> Paused =
            typeof(RencounterManager).FieldRefAccess<bool>("_bPause");

        [HarmonyPatch(typeof(RencounterManager), nameof(RencounterManager.StartRencounter))]
        private static class Patch_Start
        {
            private static void Prefix(BattleUnitView enemy, BattleUnitView librarian)
            {
                Restore();
                var lanes = GroupCombat_Battle.GetPlayback(enemy.model.battleCardResultLog);
                if (lanes == null || lanes.Count == 0) lanes = GroupCombat_Battle.GetPlayback(librarian.model.battleCardResultLog);
                if (lanes == null) return;
                foreach (var lane in lanes)
                {
                    var source = lane.Group.owner.view;
                    var main = source.model.faction == enemy.model.faction ? librarian : enemy;
                    var view = lane.Target.view;
                    if (view == null || view == source || view.charAppearance == null) continue;
                    int index = 0;
                    foreach (var participant in Participants)
                        if (participant.OwnsView && participant.MainOpponent == main) index++;
                    float side = Mathf.Sign(main.WorldPosition.x - source.WorldPosition.x);
                    float spacing = SingletonBehavior<HexagonalMapManager>.Instance.tileSize *
                        Mathf.Max(1f, main.camRotationFollower.localScale.x, view.camRotationFollower.localScale.x);
                    // Stagger the two ranks in depth so the figures can still be read at contact.
                    int row = index / 2 + 1;
                    bool back = index % 2 == 0;
                    Participants.Add(new Participant {
                        Lane = lane, MainOpponent = main, Origin = view.WorldPosition,
                        OwnsView = view != enemy && view != librarian && !Participants.Exists(p => p.View == view),
                        OriginalDirection = lane.Target.direction, OriginalMotion = view.charAppearance.GetCurrentMotionDetail(),
                        Offset = spacing * new Vector3(side * 3.5f * (index + 1), 0f, (back ? 3.5f : -3.5f) * row),
                        ContactOffset = spacing * new Vector3(side * (2.5f + 1.45f * index), 0f, (back ? 2.8f : -2.8f) * row)
                    });
                }
            }

            private static void Postfix()
            {
                foreach (var p in Participants)
                {
                    if (!p.OwnsView) continue;
                    var view = p.View;
                    var card = p.Lane.Log?.usedCard;
                    string skin = card?.GetSkin();
                    if (!string.IsNullOrEmpty(skin))
                    {
                        p.OriginalSkin = view.GetCurrentSkinInfo();
                        if (card.GetSkinType() == LOR_DiceSystem.CardSkinType.EGO || view.model.faction == Faction.Enemy)
                            view.ChangeEgoSkin(skin, bookNameChange: false);
                        else view.ChangeSkin(skin);
                        int height = card.GetSkinHeight();
                        if (height > 0) view.ChangeHeight(height);
                        view.StartEgoSkinChangeEffect("UI_WORLD");
                    }
                    view.charAppearance.ChangeLayer("UI_WORLD");
                    view.charAppearance.ChangeColor(Color.white);
                    view.unitBottomStatUI.ChangeLayer("UI_WORLD", "UI_WORLD");
                    view.unitBottomStatUI.ChangeChildCanvasOrder("Character", 0);
                    view.unitBottomStatUI.EnableCanvas(true);
                    view.unitBottomStatUI.SetIdentityLightActive(true);
                    view.model.OnLayerChanged("UI_WORLD");
                    view.model.UpdateDirection(p.Lane.Group.owner.view.WorldPosition);
                    view.charAppearance.ChangeMotion(ActionDetail.Move);
                }
            }
        }

        [HarmonyPatch(typeof(BattleCamManager), nameof(BattleCamManager.FollowUnits))]
        private static class Patch_FrameGroup
        {
            private static void Prefix(bool isAction, ref List<BattleUnitModel> modelList)
            {
                if (!isAction || Participants.Count == 0 || modelList == null || modelList.Count != 2) return;
                var first = Participants[0];
                if (!modelList.Contains(first.MainOpponent.model) || !modelList.Contains(first.Lane.Group.owner)) return;
                modelList = new List<BattleUnitModel>(modelList);
                foreach (var p in Participants)
                    if (!modelList.Contains(p.Lane.Target)) modelList.Add(p.Lane.Target);
            }
        }

        [HarmonyPatch(typeof(RencounterManager), "Update")]
        private static class Patch_Move
        {
            private static void Postfix(RencounterManager __instance, bool ____bPause)
            {
                if (Participants.Count == 0 || ending || closing || ____bPause || !__instance.IsRunning ||
                    SingletonBehavior<BattleCamManager>.Instance.stopFocusByRencounter) return;
                foreach (var p in Participants)
                {
                    if (!p.OwnsView || p.Fell) continue;
                    var view = p.View;
                    var center = p.Lane.Group.owner.view.WorldPosition;
                    var anchor = p.MainOpponent.WorldPosition + p.Offset;
                    if (p.AtContact && (p.Attacking || Time.time < p.HoldUntil)) anchor = p.ContactPosition;
                    view.WorldPosition = Vector3.MoveTowards(view.WorldPosition, anchor, 75f * Time.deltaTime);
                    view.model.UpdateDirection(center);
                    if (!p.Attacking && Time.time >= p.HoldUntil)
                    {
                        var pose = (view.WorldPosition - anchor).sqrMagnitude > 1f ? ActionDetail.Move :
                            p.Beat?.IsFarAtk() == true ? ActionDetail.Aim : ActionDetail.Default;
                        if (view.charAppearance.GetCurrentMotionDetail() != pose) view.charAppearance.ChangeMotion(pose);
                    }
                }
            }
        }

        [HarmonyPatch(typeof(RencounterManager), "EnableUI")]
        private static class Patch_Use
        {
            private static void Postfix(RencounterStateTimer timer)
            {
                if (Participants.Count == 0 || started || !timer.IsStart) return;
                started = true;
                foreach (var p in Participants) GroupCombat_EncounterEffects.Invoke(p.Lane, p.Lane.Log?.useCardEvent);
            }
        }

        [HarmonyPatch(typeof(RencounterManager), "CheckMovingStateBeforeRoll")]
        private static class Patch_Beat
        {
            private static void Postfix(BattleCardBehaviourResult ____currentEnemyBehaviourResult,
                BattleCardBehaviourResult ____currentLibrarianBehaviourResult, BattleUnitView ____enemy)
            {
                foreach (var p in Participants)
                {
                    var main = p.Lane.Group.owner == ____enemy.model ? ____currentEnemyBehaviourResult : ____currentLibrarianBehaviourResult;
                    p.Beat = p.Lane.GetResult(main);
                    p.SourceBeat = p.Lane.GetGroupResult(main);
                    p.Rolled = p.Struck = p.Attacking = p.AtContact = false;
                    if (p.OwnsView && !p.Fell)
                        p.View.charAppearance.ChangeMotion(p.Beat?.IsFarAtk() == true ? ActionDetail.Aim : ActionDetail.Default);
                }
            }
        }

        [HarmonyPatch(typeof(RencounterManager), "PrintLibrarianVanillaDice")]
        private static class Patch_Roll
        {
            private static void Prefix()
            {
                foreach (var p in Participants)
                {
                    if (p.Rolled || p.Beat == null) continue;
                    p.Rolled = true;
                    GroupCombat_EncounterEffects.Invoke(p.Lane, p.Beat.rolldiceEvent);
                }
            }
        }

        [HarmonyPatch(typeof(RencounterManager), "SetMovingStateByActionResult")]
        private static class Patch_StrikeMotion
        {
            private static void Prefix()
            {
                foreach (var p in Participants)
                {
                    p.Attacking = true;
                    if (!p.OwnsView || p.Fell || p.Beat?.hasBehaviour != true) continue;
                    p.View.charAppearance.ChangeMotion(p.Beat.diceBehaviourResult.actionDetail);
                }
            }
        }

        [HarmonyPatch(typeof(RencounterManager), "MoveRoutine")]
        private static class Patch_CloseTogether
        {
            private static void Postfix(RencounterManager __instance, RencounterManager.ActionAfterBehaviour winner,
                RencounterManager.ActionAfterBehaviour loser, ref IEnumerator __result)
            {
                if (Participants.Count == 0) return;
                KeepInReach(winner.infoList);
                KeepInReach(loser.infoList);
                __result = CloseTogether(__instance, __result, winner, loser);
            }

            private static void KeepInReach(List<RencounterManager.MovingAction> motions)
            {
                // The two-person knockback can send one fighter across the map while
                // the others are still striking. Retain the hit pose, effects and delay.
                foreach (var motion in motions)
                {
                    if (motion.moveState == CharMoveState.Knockback)
                    {
                        motion.moveState = CharMoveState.MoveBack;
                        motion.dstRatio = SingletonBehavior<HexagonalMapManager>.Instance.tileSize * 1.25f;
                    }
                }
            }

            private static IEnumerator CloseTogether(RencounterManager manager, IEnumerator original,
                RencounterManager.ActionAfterBehaviour winner, RencounterManager.ActionAfterBehaviour loser)
            {
                // Ruina sets its motion-running flag and yields before emitting the hit.
                // Spend that windup on one shared approach before releasing its impact.
                if (!original.MoveNext()) yield break;
                yield return original.Current;
                var w = winner.view;
                var l = loser.view;
                Vector3 wStart = w.WorldPosition, lStart = l.WorldPosition;
                float tile = SingletonBehavior<HexagonalMapManager>.Instance.tileSize;
                var step = Vector3.ClampMagnitude((lStart - wStart) * 0.22f, tile * 1.6f);
                var wEnd = winner.behaviourResultData.IsFarAtk() ? wStart : wStart + step;
                var lEnd = loser.behaviourResultData.IsFarAtk() ? lStart : lStart - step;
                foreach (var p in Participants)
                {
                    if (!p.OwnsView || p.Fell) continue;
                    p.ApproachStart = p.View.WorldPosition;
                    if (p.Beat?.hasBehaviour == true && !p.Beat.IsFarAtk())
                        p.View.charAppearance.ChangeMotion(ActionDetail.Move);
                }
                closing = true;
                float elapsed = 0f;
                while (elapsed < 0.24f && Participants.Count > 0)
                {
                    if (!Paused(manager)) elapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, elapsed / 0.24f);
                    w.WorldPosition = Vector3.Lerp(wStart, wEnd, t);
                    l.WorldPosition = Vector3.Lerp(lStart, lEnd, t);
                    foreach (var p in Participants)
                    {
                        if (!p.OwnsView || p.Fell || p.Beat == null) continue;
                        var source = p.Lane.Group.owner.view;
                        var dst = p.Beat.IsFarAtk() ? p.ApproachStart : source.WorldPosition + p.ContactOffset;
                        // Keep the attacking silhouettes distinct even when the main pair
                        // meets exactly where a secondary fighter's weapon reaches.
                        float side = Mathf.Sign(p.Offset.x);
                        float mainX = p.MainOpponent.WorldPosition.x;
                        float clearance = Mathf.Abs(p.Offset.x) * 0.55f;
                        if (!p.Beat.IsFarAtk() && Mathf.Abs(mainX - source.WorldPosition.x) < tile * 5.5f &&
                            (dst.x - mainX) * side < clearance)
                            dst.x = mainX + side * clearance;
                        p.View.WorldPosition = Vector3.Lerp(p.ApproachStart, dst, t);
                        p.ContactPosition = dst;
                        p.AtContact = true;
                        p.View.model.UpdateDirection(source.WorldPosition);
                        if (t >= 0.52f && p.Beat.hasBehaviour)
                            p.View.charAppearance.ChangeMotion(p.Beat.diceBehaviourResult.actionDetail);
                    }
                    yield return null;
                }
                closing = false;
                while (Participants.Count > 0 && original.MoveNext()) yield return original.Current;
            }
        }

        private static void PlayImpact(RencounterManager manager)
        {
            foreach (var p in Participants)
            {
                if (p.Struck || p.Beat == null || p.SourceBeat == null) continue;
                p.Struck = true;
                p.HoldUntil = Time.time + 0.24f;
                GroupCombat_EncounterEffects.Play(manager, p.Lane, p.SourceBeat, p.Beat);
                if (p.OwnsView && !p.Beat.ignoreDamagedMotion && (p.Beat.dmgListTaken.Count > 0 || p.Beat.breakListTaken.Count > 0))
                {
                    p.View.charAppearance.ChangeMotion(ActionDetail.Damaged);
                    var away = (p.View.WorldPosition - p.Lane.Group.owner.view.WorldPosition).normalized;
                    p.ContactPosition = p.View.WorldPosition + away * SingletonBehavior<HexagonalMapManager>.Instance.tileSize * 0.8f;
                }
            }
        }

        [HarmonyPatch(typeof(RencounterManager), "PrintDamage")]
        private static class Patch_Impact
        {
            private static void Postfix(RencounterManager __instance) => PlayImpact(__instance);
        }

        [HarmonyPatch(typeof(RencounterManager), "EndBehaviourResult")]
        private static class Patch_EndBeat
        {
            private static void Prefix(RencounterManager __instance)
            {
                // Some custom main-page motions suppress their own damage-print event.
                PlayImpact(__instance);
                foreach (var p in Participants)
                {
                    if (p.OwnsView && !p.Fell && p.Beat?.isDead == true)
                    {
                        p.Fell = true;
                        p.View.StartDeadEffect();
                    }
                    p.Beat = p.SourceBeat = null;
                    p.Attacking = false;
                }
            }
        }

        [HarmonyPatch(typeof(RencounterManager), nameof(RencounterManager.EndRencounter))]
        private static class Patch_End
        {
            private static void Prefix()
            {
                if (Participants.Count == 0 || ending) return;
                ending = true;
                foreach (var p in Participants) GroupCombat_EncounterEffects.Invoke(p.Lane, p.Lane.Log?.endCardActionEvent);
            }

            private static void Postfix(RencounterManager __instance)
            {
                if (!__instance.IsRunning) Restore();
            }
        }

        [HarmonyPatch(typeof(RencounterManager), nameof(RencounterManager.EndRencounterForcely))]
        private static class Patch_Interrupt
        {
            private static void Postfix() => Restore();
        }

        [HarmonyPatch(typeof(StageController), nameof(StageController.EndBattle))]
        private static class Patch_BattleEnd
        {
            private static void Prefix() => Restore();
        }

        private static void Restore()
        {
            foreach (var p in Participants)
            {
                if (!p.OwnsView) continue;
                var view = p.View;
                if (view == null || view.charAppearance == null) continue;
                if (p.OriginalSkin != null)
                {
                    view.ChangeSkinBySkinInfo(p.OriginalSkin);
                    view.StartEgoSkinChangeEffect("Character");
                }
                view.charAppearance.ChangeLayer("Character");
                view.unitBottomStatUI.ChangeLayer("CharacterUI", "Character");
                view.unitBottomStatUI.ChangeChildCanvasOrder("CharacterUI", 0);
                view.unitBottomStatUI.SetIdentityLightActive(false);
                view.model.OnLayerChanged("Character");
                if (view.model.IsDeadReal() || view.model.IsExtinction()) continue;
                view.WorldPosition = p.Origin;
                view.model.direction = p.OriginalDirection;
                view.charAppearance.ChangeMotion(p.OriginalMotion);
                view.unitBottomStatUI.EnableCanvas(true);
            }
            Participants.Clear();
            ending = started = closing = false;
        }
    }
}
