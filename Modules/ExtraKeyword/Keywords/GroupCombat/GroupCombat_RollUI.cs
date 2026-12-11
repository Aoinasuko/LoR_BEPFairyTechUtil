using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BEPKeywordSet
{
    // One display per real sub-clash. Each uses Ruina's combat HUD prefab and
    // the recorded result for this beat, including the remaining dice at roll time.
    internal sealed class GroupCombat_RollUI : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<BattleUnitDiceActionUI, List<BattleSimpleActionUI_Dice>> Dice =
            AccessTools.FieldRefAccess<BattleUnitDiceActionUI, List<BattleSimpleActionUI_Dice>>("_remainDiceList");
        private static readonly AccessTools.FieldRef<BattleUnitDiceActionUI, Image> Top =
            AccessTools.FieldRefAccess<BattleUnitDiceActionUI, Image>("_frame");
        private static readonly AccessTools.FieldRef<BattleUnitDiceActionUI, Image> FirstDieFrame =
            AccessTools.FieldRefAccess<BattleUnitDiceActionUI, Image>("_frame2");
        private static readonly AccessTools.FieldRef<BattleUnitDiceActionUI, Image> Artwork =
            AccessTools.FieldRefAccess<BattleUnitDiceActionUI, Image>("img_artwork");
        private static readonly Vector3[] Corners = new Vector3[4];
        private static GroupCombat_RollUI active;
        private readonly List<Stack> stacks = new List<Stack>();
        private List<GroupCombat_Battle.Lane> lanes;
        private Row librarian, enemy;
        private bool beatReady, revealed;

        private sealed class Row
        {
            internal GroupCombat_Battle.Lane Lane;
            internal BattleUnitDiceActionUI View;
            internal BattleCardBehaviourResult Beat;
            internal GroupCombat_PresentationPortrait Portrait;
            internal bool Shared;

            internal void PlacePortrait(Camera camera)
            {
                var art = PictureBounds(View, camera);
                var icon = Portrait.Root;
                icon.localPosition = Vector3.zero;
                icon.localScale = Vector3.one;
                var natural = ScreenRect(icon, camera);
                float scale = art.height * 0.38f / Mathf.Max(1f, natural.height);
                var right = camera.WorldToScreenPoint(icon.TransformPoint(Vector3.right));
                var center = camera.WorldToScreenPoint(icon.position);
                icon.localScale = new Vector3(right.x < center.x ? -scale : scale, scale, scale);
                var bounds = ScreenRect(icon, camera);
                float inset = art.height * 0.035f;
                MoveOnScreen(icon, camera, art.xMax - inset - bounds.xMax, art.yMin + inset - bounds.yMin);
            }

            internal void Prepare(BattleCardBehaviourResult result)
            {
                Beat = result;
                View.currentDice = null;
                View.StopRoulette();
                var slots = Dice(View);
                foreach (var die in slots)
                {
                    if (die.gameObject.activeSelf) die.OffDiceValue();
                    die.gameObject.SetActive(false);
                }
                if (result == null) return;
                if (HasRoll(result))
                {
                    slots[0].gameObject.SetActive(true);
                    slots[0].PrepareDice(new List<BattleCardBehaviourResult> { result });
                    slots[0].SetCenterIcon(true);
                }
                var remaining = result.currentAllDiceState.StartBehaviours;
                int slot = 1;
                foreach (var die in remaining)
                {
                    if (slot >= slots.Count) break;
                    if (die.isSkip || die.isDestroyed || die.isWinAgainstFarAtk) continue;
                    var next = slots[slot++];
                    next.gameObject.SetActive(true);
                    next.PrepareDice(die);
                    next.SetCenterIcon(true);
                }
            }

            internal void Reveal()
            {
                if (!HasRoll(Beat) || !View.isActiveAndEnabled || !View.rootCanvas.enabled) return;
                int value = Beat.resultDiceValue;
                var color = value > Beat.vanillaDiceValue ? BattleDiceValueColor.Increase :
                    value < Beat.vanillaDiceValue ? BattleDiceValueColor.Decrease : BattleDiceValueColor.Normal;
                View.SetDiceNew(Beat.resultDiceMax, value, true, color);
            }
        }

        private static bool HasRoll(BattleCardBehaviourResult beat) =>
            beat != null && beat.hasBehaviour && beat.behaviourRawData != null && beat.resultDiceValue >= 0 &&
            !beat.diceBehaviourResult.skip && !beat.diceBehaviourResult.passingEvasion;

        private sealed class Stack
        {
            internal BattleUnitDiceActionUI Main;
            internal Vector3 Origin, Scale;
            internal Faction Faction;
            internal List<Row> Rows = new List<Row>();

            internal void Layout(Camera camera)
            {
                if (Main == null) return;
                var root = Main.transform;
                root.localPosition = Origin;
                var scale = Scale;
                scale.x = Mathf.Abs(scale.x) * Mathf.Sign(root.localScale.x);
                root.localScale = scale;
                const float subScale = 0.85f;
                float top = camera.pixelRect.yMax - camera.pixelHeight * 0.165f;
                float bottomMargin = Rows.Count >= 2 ? 0.23f : 0.145f;
                float bottom = camera.pixelRect.yMin + camera.pixelHeight * bottomMargin;
                float gap = Mathf.Min(camera.pixelHeight * 0.019f, (top - bottom) * 0.10f / Rows.Count);
                float margin = camera.pixelWidth * 0.05f;
                var area = BoundsOf(Main, camera);
                float height = area.height, width = area.width;
                foreach (var row in Rows)
                {
                    var copy = row.View.transform;
                    copy.localPosition = root.localPosition;
                    copy.localRotation = root.localRotation;
                    copy.localScale = scale * subScale;
                    var bounds = BoundsOf(row.View, camera);
                    height += bounds.height;
                    width = Mathf.Max(width, bounds.width);
                }
                float fit = Mathf.Min((top - bottom - gap * Rows.Count) / Mathf.Max(1f, height),
                    camera.pixelWidth * 0.26f / Mathf.Max(1f, width));
                bool rightSide = (Faction == Faction.Player) ==
                    (Singleton<StageController>.Instance.AllyFormationDirection == Direction.RIGHT);
                float halfWidth = width * fit * 0.5f;
                float x = rightSide ? camera.pixelRect.xMax - margin - halfWidth : camera.pixelRect.xMin + margin + halfWidth;
                float y = (bottom + top - height * fit - gap * Rows.Count) * 0.5f;
                root.localScale = scale * fit;
                area = BoundsOf(Main, camera);
                MoveOnScreen(root, camera, x - area.center.x, y - area.yMin);
                float nextBottom = y + area.height + gap;
                foreach (var row in Rows)
                {
                    var copy = row.View.transform;
                    copy.localScale = root.localScale * subScale;
                    var bounds = BoundsOf(row.View, camera);
                    MoveOnScreen(copy, camera, x - bounds.center.x, nextBottom - bounds.yMin);
                    row.PlacePortrait(camera);
                    nextBottom += bounds.height + gap;
                }
            }
        }

        private static Rect BoundsOf(BattleUnitDiceActionUI view, Camera camera)
        {
            var rect = PictureBounds(view, camera);
            Encapsulate(ref rect, Top(view).rectTransform, camera);
            Encapsulate(ref rect, FirstDieFrame(view).rectTransform, camera);
            return rect;
        }

        private static Rect PictureBounds(BattleUnitDiceActionUI view, Camera camera)
        {
            var art = Artwork(view).rectTransform;
            var image = ScreenRect(art, camera);
            var mask = ScreenRect((RectTransform)art.parent, camera);
            return Rect.MinMaxRect(Mathf.Max(image.xMin, mask.xMin), Mathf.Max(image.yMin, mask.yMin),
                Mathf.Min(image.xMax, mask.xMax), Mathf.Min(image.yMax, mask.yMax));
        }

        private static Rect ScreenRect(RectTransform item, Camera camera)
        {
            var rect = new Rect();
            rect.min = rect.max = camera.WorldToScreenPoint(item.position);
            Encapsulate(ref rect, item, camera);
            return rect;
        }

        private static void Encapsulate(ref Rect rect, RectTransform item, Camera camera)
        {
            item.GetWorldCorners(Corners);
            foreach (var corner in Corners)
            {
                Vector2 p = camera.WorldToScreenPoint(corner);
                rect.min = Vector2.Min(rect.min, p);
                rect.max = Vector2.Max(rect.max, p);
            }
        }

        private static void MoveOnScreen(Transform item, Camera camera, float dx, float dy)
        {
            var position = camera.WorldToScreenPoint(item.position);
            item.position = camera.ScreenToWorldPoint(position + new Vector3(dx, dy, 0f));
        }

        [HarmonyPatch(typeof(RencounterManager), "EnableUI")]
        private static class Patch_Start
        {
            private static void Postfix(RencounterManager __instance, RencounterStateTimer timer,
                BattleUnitView ____enemy, BattleUnitView ____librarian)
            {
                if (!timer.IsStart || active != null) return;
                var lanes = GroupCombat_Battle.GetPlayback(____enemy.model.battleCardResultLog);
                if (lanes == null || lanes.Count == 0)
                    lanes = GroupCombat_Battle.GetPlayback(____librarian.model.battleCardResultLog);
                if (lanes == null || lanes.Count == 0) return;
                active = __instance.gameObject.AddComponent<GroupCombat_RollUI>();
                active.lanes = lanes;
                active.librarian = new Row { View = ____librarian.diceActionUI,
                    Shared = lanes.Exists(lane => lane.Group == ____librarian.model.battleCardResultLog.playingCard) };
                active.enemy = new Row { View = ____enemy.diceActionUI,
                    Shared = lanes.Exists(lane => lane.Group == ____enemy.model.battleCardResultLog.playingCard) };
                foreach (var lane in lanes)
                {
                    if (lane.Page?.card == null || lane.Log == null) continue;
                    var main = lane.Group.owner == ____librarian.model ? ____enemy : ____librarian;
                    active.Add(main, lane);
                }
            }
        }

        private void Add(BattleUnitView main, GroupCombat_Battle.Lane lane)
        {
            var anchor = main.diceActionUI;
            var stack = stacks.Find(item => item.Main == anchor);
            if (stack == null)
            {
                stack = new Stack { Main = anchor, Origin = anchor.transform.localPosition,
                    Scale = anchor.transform.localScale, Faction = main.model.faction };
                stacks.Add(stack);
            }
            // Clone a sibling, so the main card's changing facing is applied exactly
            // once. Its bound unit supplies the native faction colors and text orientation.
            var view = Instantiate(anchor, anchor.transform.parent);
            view.name = "Group Combat roll " + (stack.Rows.Count + 1);
            var raycaster = view.GetComponent<GraphicRaycaster>();
            if (raycaster != null) raycaster.enabled = false;
            view.rootCanvas.enabled = false;
            view.InitWithoutLog(lane.Page);
            view.InitDicesWithoutLog(lane.Log.usedDiceList);
            var art = Artwork(view).rectTransform;
            // A sibling of the artwork mask stays above the image without inheriting its clip.
            var portrait = new GroupCombat_PresentationPortrait(art.parent.parent, art.rect.height * 0.38f);
            portrait.Bind(lane.Target);
            stack.Rows.Add(new Row { Lane = lane, View = view, Portrait = portrait });
        }

        [HarmonyPatch(typeof(RencounterManager), "CheckMovingStateBeforeRoll")]
        private static class Patch_Beat
        {
            private static void Postfix(RencounterManager __instance, BattleUnitView ____librarian, BattleUnitView ____enemy,
                BattleCardBehaviourResult ____currentLibrarianBehaviourResult, BattleCardBehaviourResult ____currentEnemyBehaviourResult)
            {
                if (active == null) return;
                active.beatReady = true;
                active.revealed = false;
                active.librarian.Prepare(active.MainRoll(____librarian.model, ____currentLibrarianBehaviourResult));
                active.enemy.Prepare(active.MainRoll(____enemy.model, ____currentEnemyBehaviourResult));
                foreach (var stack in active.stacks)
                    foreach (var row in stack.Rows)
                        row.Prepare(row.Lane.GetResult(____currentLibrarianBehaviourResult));
                if ((__instance.playAuto && !__instance.forbidAutoPlay) || !HasRoll(____currentLibrarianBehaviourResult))
                    active.RevealTogether();
            }
        }

        // A primary target can have run out of dice while the same source die
        // still rolls against a secondary. Use its recorded roll in that case.
        private BattleCardBehaviourResult MainRoll(BattleUnitModel unit, BattleCardBehaviourResult primaryBeat)
        {
            if (HasRoll(primaryBeat)) return primaryBeat;
            foreach (var lane in lanes)
            {
                if (lane.Group != unit.battleCardResultLog.playingCard) continue;
                var result = lane.GetGroupResult(primaryBeat);
                if (HasRoll(result)) return result;
            }
            return primaryBeat;
        }

        private void RevealTogether()
        {
            if (!beatReady || revealed) return;
            revealed = true;
            librarian.Reveal();
            enemy.Reveal();
            foreach (var stack in stacks)
                foreach (var row in stack.Rows) row.Reveal();
        }

        [HarmonyPatch(typeof(RencounterManager), "OnRollDiceInRecounter")]
        private static class Patch_ManualRoll
        {
            private static void Postfix() => active?.RevealTogether();
        }

        [HarmonyPatch(typeof(RencounterManager), "PrintActivatedAbility")]
        private static class Patch_NoInput
        {
            // Some special or counter-only pages have no native input step.
            private static void Prefix() => active?.RevealTogether();
        }

        // The native input, sound, callbacks and phase progression still run.
        // Only their individual vanilla/final number writes are replaced by the
        // single group reveal. In manual mode Ruina's one input prompt remains.
        [HarmonyPatch]
        private static class Patch_NativeRolls
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                var type = typeof(RencounterManager);
                yield return AccessTools.Method(type, "PrintEnemyVanillaDice");
                yield return AccessTools.Method(type, "PrintEnemyResultDice");
                yield return AccessTools.Method(type, "WaitLibrarian");
                yield return AccessTools.Method(type, "PrintLibrarianVanillaDice");
                yield return AccessTools.Method(type, "PrintLibrarianResultDice");
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var type = typeof(BattleUnitDiceActionUI);
                return Transpilers.MethodReplacer(Transpilers.MethodReplacer(instructions,
                    AccessTools.Method(type, nameof(BattleUnitDiceActionUI.SetDiceNew)),
                    AccessTools.Method(typeof(Patch_NativeRolls), nameof(ShowNumber))),
                    AccessTools.Method(type, nameof(BattleUnitDiceActionUI.RollRoulette)),
                    AccessTools.Method(typeof(Patch_NativeRolls), nameof(ShowRoulette)));
            }

            private static void ShowNumber(BattleUnitDiceActionUI view, int face, int value, bool final, BattleDiceValueColor color)
            {
                if (active == null || !active.beatReady || (view != active.librarian.View && view != active.enemy.View))
                    view.SetDiceNew(face, value, final, color);
            }

            private static void ShowRoulette(BattleUnitDiceActionUI view, Queue<BattleEmotionCardModel> passives)
            {
                if (active == null || !active.beatReady || view != active.librarian.View ||
                    (!active.revealed && HasRoll(active.librarian.Beat))) view.RollRoulette(passives);
            }
        }

        [HarmonyPatch(typeof(BattleUnitDiceActionUI), nameof(BattleUnitDiceActionUI.StartActionResultDestroyedDice))]
        private static class Patch_KeepSharedNumber
        {
            private static bool Prefix(BattleUnitDiceActionUI __instance)
            {
                if (active == null || !active.revealed) return true;
                // Losing the main comparison alone must not remove a shared die
                // before the other opponents' hit and block animations finish.
                return !(active.librarian.Shared && active.librarian.View == __instance ||
                    active.enemy.Shared && active.enemy.View == __instance);
            }
        }

        private void LateUpdate()
        {
            var manager = SingletonBehavior<RencounterManager>.Instance;
            if (manager == null || !manager.IsRunning) { Close(); return; }
            var cameras = SingletonBehavior<BattleCamManager>.Instance;
            if (cameras == null) return;
            var camera = cameras.CharacterUiCam ?? cameras.mainCam;
            if (camera != null)
                foreach (var stack in stacks) stack.Layout(camera);
        }

        // A skipped replay can immediately enter another encounter in the same frame.
        [HarmonyPatch(typeof(RencounterManager), nameof(RencounterManager.StartRencounter))]
        private static class Patch_Clear
        {
            private static void Prefix() { if (active != null) active.Close(); }
        }

        private void Close()
        {
            OnDestroy();
            enabled = false;
            Destroy(this);
        }

        private void OnDestroy()
        {
            foreach (var stack in stacks)
            {
                if (stack.Main != null)
                {
                    stack.Main.transform.localPosition = stack.Origin;
                    var scale = stack.Scale;
                    scale.x = Mathf.Abs(scale.x) * Mathf.Sign(stack.Main.transform.localScale.x);
                    stack.Main.transform.localScale = scale;
                }
                foreach (var row in stack.Rows)
                    if (row.View != null)
                    {
                        row.View.gameObject.SetActive(false);
                        Destroy(row.View.gameObject);
                    }
            }
            stacks.Clear();
            if (active == this) active = null;
        }
    }
}
