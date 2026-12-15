using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPFTU.SimulationBattle
{
    internal static partial class InteractionDiscovery
    {
        // These widgets never enter the live player's hand. Their inactive parent also
        // prevents Unity's Start/Update and presentation coroutines from running on them.
        private sealed class InteractionView : IDisposable
        {
            internal readonly GameObject Root = new GameObject("Simulated hand");
            internal readonly GameObject Open = new GameObject("Simulated hand visibility");
            internal readonly BattleManagerUI Manager;
            internal readonly BattleUnitCardsInHandUI Hand;
            internal readonly EventSystem Events;
            internal BattleDiceCardUI Slot;
            internal readonly Gesture Gesture;
            internal readonly BattleUnitModel Actor;

            internal InteractionView(Gesture gesture, BattleUnitModel actor, BattleDiceCardModel page)
            {
                Gesture = gesture;
                Actor = actor;
                Root.SetActive(false);
                Root.hideFlags = Open.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    Manager = Root.AddComponent<BattleManagerUI>();
                    Hand = Root.AddComponent<BattleUnitCardsInHandUI>();
                    Events = Root.AddComponent<EventSystem>();
                    Manager.ui_unitCardsInHand = Hand;
                    Manager.ui_unitInformation = Manager.ui_unitInformationPlayer = Root.AddComponent<BattleUnitInformationUI>();
                    var slots = new List<BattleDiceCardUI>();
                    foreach (var card in actor.allyCardDetail.Hand())
                    {
                        var widget = new GameObject("Hand page", typeof(RectTransform));
                        widget.transform.SetParent(Root.transform, false);
                        var slot = widget.AddComponent<BattleDiceCardUI>();
                        Field(slot, "_cardModel", card);
                        bool focus = ReferenceEquals(card, page);
                        if (focus) Slot = slot;
                        Field(slot, "_bEntered", focus);
                        Field(slot, "_bClicked", focus && gesture.Selected);
                        slots.Add(slot);
                    }
                    Field(Hand, "_rootObj", Open);
                    Field(Hand, "_selectedUnit", actor);
                    Field(Hand, "_hOveredUnit", actor);
                    Field(Hand, "_cardList", slots);
                    Field(Hand, "_activatedCardList", new List<BattleDiceCardUI>(slots));
                    Field(Hand, "_selectedCard", gesture.Selected ? Slot : null);
                }
                catch { Dispose(); throw; }
            }

            internal Component Attach(Type type, string where, BattleDiceCardModel page)
            {
                var keys = ComponentKeys(where);
                where = where.Split(';')[0];
                var gameObject = where.StartsWith("card", StringComparison.Ordinal) ? Slot.gameObject : Root;
                if (where.EndsWith("Child", StringComparison.Ordinal))
                {
                    var child = new GameObject("Input receiver", typeof(RectTransform));
                    child.transform.SetParent(gameObject.transform, false);
                    gameObject = child;
                }
                var component = gameObject.AddComponent(type);
                // A live component often caches GetComponentInParent references in Start.
                // Resolve these on the isolated hierarchy without running its lifecycle twice.
                foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (f.IsInitOnly) continue;
                    if (f.FieldType == typeof(BattleUnitCardsInHandUI)) f.SetValue(component, Hand);
                    else if (f.FieldType == typeof(BattleDiceCardUI)) f.SetValue(component, Slot);
                    else if (f.FieldType == typeof(BattleManagerUI)) f.SetValue(component, Manager);
                    else if (f.FieldType == typeof(BattleUnitModel)) f.SetValue(component, Actor);
                    else if (f.FieldType == typeof(BattleDiceCardModel)) f.SetValue(component, page);
                    else if (f.FieldType == typeof(KeyCode) && keys.TryGetValue(f.Name, out var key)) f.SetValue(component, key);
                }
                return component;
            }

            public void Dispose()
            {
                if (Root != null) UnityEngine.Object.DestroyImmediate(Root);
                if (Open != null) UnityEngine.Object.DestroyImmediate(Open);
            }
        }

        [ThreadStatic] private static InteractionView current;
        private static readonly Dictionary<string, FieldInfo> Fields = new Dictionary<string, FieldInfo>();
        private static void Field(object target, string name, object value)
        {
            if (!Fields.TryGetValue(name, out var field)) Fields[name] = field = target.GetType().Field(name);
            field.SetValue(target, value);
        }

        // Invoked independently in the trial worker, and once on the chosen guest page in battle.
        // True means the UI accepted delivery. The caller compares the two battle states to
        // determine whether the gesture actually had an effect on this particular page.
        internal static bool Invoke(string key, BattleUnitModel actor, BattleDiceCardModel card)
        {
            Discover();
            if (!Gestures.ContainsKey(key)) ImportComponent(key);
            if (current != null || !Gestures.TryGetValue(key, out var gesture) || actor == null || card == null ||
                actor.allyCardDetail == null || !actor.allyCardDetail.Hand().Contains(card)) return false;
            using (var view = new InteractionView(gesture, actor, card))
            {
                current = view;
                try
                {
                    object target = gesture.Attachment != null ? view.Attach(gesture.Target.DeclaringType, gesture.Attachment, card) :
                        gesture.Target.DeclaringType == typeof(BattleUnitCardsInHandUI) ? (object)view.Hand : view.Slot;
                    var parameters = gesture.Target.GetParameters();
                    object[] args = null;
                    if (parameters.Length != 0)
                    {
                        if (parameters.Length != 1 || !typeof(BaseEventData).IsAssignableFrom(parameters[0].ParameterType)) return false;
                        var pointer = new PointerEventData(view.Events) {
                            button = (PointerEventData.InputButton)((int)gesture.Key - (int)KeyCode.Mouse0),
                            pointerEnter = view.Slot.gameObject, pointerPress = view.Slot.gameObject,
                            pointerCurrentRaycast = new RaycastResult { gameObject = view.Slot.gameObject },
                            clickCount = 1, eligibleForClick = true
                        };
                        args = new object[] { pointer };
                    }
                    gesture.Target.Invoke(target, args);
                    return true;
                }
                finally { current = null; }
            }
        }

        private static bool IsVirtual() => current != null;
        private static Vector3 MousePosition() => current == null ? Input.mousePosition : Vector3.zero;
        private static Faction Perspective(BattleUnitModel unit) =>
            current != null && ReferenceEquals(current.Actor, unit) ? Faction.Player : unit.faction;
        private static BattleManagerUI Manager() => current == null ? SingletonBehavior<BattleManagerUI>.Instance : current.Manager;
        private static EventSystem Events() => current == null ? EventSystem.current : current.Events;
        private static StageController.StagePhase Phase(StageController stage) =>
            current == null ? stage.Phase : StageController.StagePhase.ApplyLibrarianCardPhase;

        // The raycast still returns the exact physical card from this actor's hand.
        private static void Raycast(EventSystem events, PointerEventData pointer, List<RaycastResult> hits)
        {
            if (current == null) { events.RaycastAll(pointer, hits); return; }
            hits.Clear();
            hits.Add(new RaycastResult { gameObject = current.Slot.gameObject });
        }

        private static bool Matches(KeyCode key, bool held, bool released)
        {
            var gesture = current.Gesture;
            int modifier = Modifier(key);
            if (held && modifier != 0) return (gesture.Modifiers & modifier) != 0;
            return gesture.Key == key && gesture.Release == released;
        }
        private static bool GetKeyDown(KeyCode key) => current == null ? Input.GetKeyDown(key) : Matches(key, false, false);
        private static bool GetKeyUp(KeyCode key) => current == null ? Input.GetKeyUp(key) : Matches(key, false, true);
        private static bool GetKey(KeyCode key) => current == null ? Input.GetKey(key) : Matches(key, true, false);
        private static bool GetKeyDown(string key) => current == null ? Input.GetKeyDown(key) : Enum.TryParse(key, true, out KeyCode parsed) && GetKeyDown(parsed);
        private static bool GetKeyUp(string key) => current == null ? Input.GetKeyUp(key) : Enum.TryParse(key, true, out KeyCode parsed) && GetKeyUp(parsed);
        private static bool GetKey(string key) => current == null ? Input.GetKey(key) : Enum.TryParse(key, true, out KeyCode parsed) && GetKey(parsed);
        private static bool GetMouseButtonDown(int button) => current == null ? Input.GetMouseButtonDown(button) : GetKeyDown((KeyCode)((int)KeyCode.Mouse0 + button));
        private static bool GetMouseButtonUp(int button) => current == null ? Input.GetMouseButtonUp(button) : GetKeyUp((KeyCode)((int)KeyCode.Mouse0 + button));
        private static bool GetMouseButton(int button) => current == null ? Input.GetMouseButton(button) : GetKey((KeyCode)((int)KeyCode.Mouse0 + button));
        private static bool StockKeyDown(KeyCode key) => current == null && Input.GetKeyDown(key);
        private static bool StockMouseDown(int button) => current == null && Input.GetMouseButtonDown(button);

        private static void PatchVisuals()
        {
            // The original Update, prefixes and postfixes still execute. The dummy deck has no
            // animation, speed-die selection or HUD objects that require repainting.
            var skip = new HarmonyMethod(typeof(InteractionDiscovery), nameof(HasRealView));
            foreach (var name in new[] { "ArrangeCardListInLerp", "ArrangeEmptyCardInLerp", "UpdateCardList", "CancelCardSelection", "UnblockOtherUnitsDice" })
                Patcher.Patch(AccessTools.DeclaredMethod(typeof(BattleUnitCardsInHandUI), name), prefix: skip);
            foreach (var name in new[] { "CloseUnitInformation", "ReleaseSelectedCard" })
                Patcher.Patch(AccessTools.DeclaredMethod(typeof(BattleUnitInformationUI), name), prefix: skip);
        }

        private static bool HasRealView(Component __instance) => current == null || __instance.gameObject != current.Root;
    }
}
