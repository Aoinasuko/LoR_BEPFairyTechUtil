using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPFTU.SimulationBattle
{
    // Discover the actual installed UI callbacks, including helper calls inserted by transpilers.
    // A gesture id names input and widget state and can be replayed in another Unity process.
    internal static partial class InteractionDiscovery
    {
        private sealed class Gesture
        {
            public KeyCode Key;
            public bool Release, Selected;
            public int Modifiers;
            public MethodInfo Target;
            public string Attachment;
            public string Id => (Attachment == null ? Target.DeclaringType.Name : "component|" + Attachment + "|" +
                Target.DeclaringType.FullName + ", " + Target.DeclaringType.Assembly.GetName().Name + "|") + "." + Target.Name + "/" + Key + "/" + Modifiers
                + (Release ? "/up" : "/down") + (Selected ? "/selected" : "/hover");
        }

        private sealed class Inputs
        {
            internal readonly HashSet<KeyCode> Keys = new HashSet<KeyCode>();
            internal int Modifiers;
            internal bool KeyUp, Poll, ModelWrite, HandAccess;
            internal readonly HashSet<MethodInfo> Adapt = new HashSet<MethodInfo>();
            internal readonly Dictionary<string, KeyCode> BoundKeys = new Dictionary<string, KeyCode>();
        }

        private const string PatchId = Entry.PatchId + ".input";
        private static readonly Harmony Patcher = new Harmony(PatchId);
        private static readonly Dictionary<string, Gesture> Gestures = new Dictionary<string, Gesture>();
        private static readonly HashSet<MethodBase> Instrumented = new HashSet<MethodBase>();
        private static bool initialized;
        internal static IEnumerable<string> Keys
        {
            get
            {
                Discover();
                DiscoverAttached();
                return Gestures.Keys.OrderBy(x => x, StringComparer.Ordinal);
            }
        }

        private static readonly HashSet<string> CardEvents = new HashSet<string>
            { "OnPointerDown", "OnPointerUp", "OnPointerClick", "OnPdSubmit", "OnClick", "Update" };

        private static void Discover()
        {
            if (initialized) return;
            initialized = true;
            foreach (var method in Harmony.GetAllPatchedMethods().OfType<MethodInfo>().ToArray())
            {
                bool hand = method.DeclaringType == typeof(BattleUnitCardsInHandUI) && method.Name == "Update";
                bool slot = method.DeclaringType == typeof(BattleDiceCardUI) && CardEvents.Contains(method.Name);
                if (!hand && !slot) continue;
                try { InspectTarget(method); }
                catch (Exception e) { Debug.LogWarning("[BEPFTU.SimulationBattle] Cannot replay " + method + ": " + e.GetBaseException().Message); }
            }
            PatchVisuals();
            Debug.Log("[BEPFTU.SimulationBattle] Discovered " + Gestures.Count + " hand input gestures: " +
                string.Join(", ", Gestures.Keys.OrderBy(x => x, StringComparer.Ordinal).Take(32).ToArray()));
        }

        private static void InspectTarget(MethodInfo target)
        {
            var callbacks = target.GetPatches()
                .Where(x => x.Owner != PatchId && x.Method?.DeclaringType != null &&
                    x.Method.DeclaringType.Assembly != typeof(InteractionDiscovery).Assembly).ToArray();
            if (callbacks.Length == 0) return;
            var assemblies = new HashSet<Assembly>(callbacks.Select(x => x.Method.DeclaringType.Assembly));
            var inputs = new Inputs();
            var pending = new Queue<MethodInfo>(callbacks.Where(x =>
                x.PatchType == HarmonyExtension.PatchType.Prefix || x.PatchType == HarmonyExtension.PatchType.Postfix)
                .Select(x => x.Method));
            var body = PatchProcessor.GetCurrentInstructions(target);
            // Imported methods in the patched body may be the handler themselves, e.g. a replacement
            // of the game's GetKeyDown(Tab). In that case the key constant is at its native call site.
            for (int i = 0; i < body.Count; i++)
            {
                if (!(body[i].operand is MethodInfo call) || !assemblies.Contains(call.DeclaringType?.Assembly)) continue;
                pending.Enqueue(call);
                if (i > 0 && call.GetParameters().Any(x => x.ParameterType == typeof(KeyCode)))
                    Record(inputs, body[i - 1], false);
            }
            Scan(assemblies, inputs, pending);
            if (target.Name == "Update" && !inputs.Poll) return;
            if (target.Name != "Update" && !inputs.Poll && !inputs.ModelWrite) return;
            foreach (var callback in inputs.Adapt) Instrument(callback);
            Instrument(target);
            AddGestures(target, inputs, null);
        }

        private static void Scan(HashSet<Assembly> assemblies, Inputs inputs, Queue<MethodInfo> pending)
        {
            var seen = new HashSet<MethodInfo>();
            while (pending.Count > 0)
            {
                var method = pending.Dequeue();
                if (!seen.Add(method) || method.ContainsGenericParameters || method.GetMethodBody() == null) continue;
                var code = PatchProcessor.GetOriginalInstructions(method);
                bool adapt = false;
                for (int i = 0; i < code.Count; i++)
                {
                    if (code[i].operand is MethodInfo call)
                    {
                        if (assemblies.Contains(call.DeclaringType?.Assembly) && !seen.Contains(call)) pending.Enqueue(call);
                        // A pointer handler may need no key poll at all. Retain handlers that
                        // call a gameplay method or use dynamic dispatch, excluding rendering hooks.
                        var owner = call.DeclaringType;
                        inputs.HandAccess |= HandType(owner) || HandType(call.ReturnType);
                        if (owner == typeof(MethodBase) && call.Name == "Invoke" ||
                            owner?.Assembly == typeof(BattleUnitModel).Assembly && !call.Name.StartsWith("Get") &&
                            !call.Name.StartsWith("get_") && !call.Name.StartsWith("Is") && !call.Name.StartsWith("Can") &&
                            (owner == typeof(BattleUnitModel) || owner == typeof(BattleDiceCardModel) || owner == typeof(BattleAllyCardDetail) ||
                             owner == typeof(BattlePlayingCardSlotDetail) || owner == typeof(BattleUnitBufListDetail)))
                            inputs.ModelWrite = true;
                        if (call.DeclaringType == typeof(Input) && i > 0 &&
                            (call.Name.StartsWith("GetKey", StringComparison.Ordinal) || call.Name.StartsWith("GetMouseButton", StringComparison.Ordinal)))
                        {
                            inputs.Poll = true;
                            inputs.KeyUp |= call.Name.EndsWith("Up", StringComparison.Ordinal);
                            Record(inputs, code[i - 1], call.Name.StartsWith("GetMouseButton", StringComparison.Ordinal),
                                call.Name.EndsWith("Down", StringComparison.Ordinal) || call.Name.EndsWith("Up", StringComparison.Ordinal));
                        }
                    }
                    if (code[i].operand is FieldInfo field)
                    {
                        inputs.HandAccess |= HandType(field.DeclaringType) || HandType(field.FieldType);
                        if (code[i].opcode == OpCodes.Stfld &&
                            (field.DeclaringType == typeof(BattleDiceCardModel) || field.DeclaringType == typeof(BattleUnitModel))) inputs.ModelWrite = true;
                    }
                    adapt |= Replacement(code[i], false) != null;
                }
                if (adapt) inputs.Adapt.Add(method);
            }
        }

        private static bool HandType(Type type) => type == typeof(BattleUnitCardsInHandUI) || type == typeof(BattleDiceCardUI);

        private static void AddGestures(MethodInfo target, Inputs inputs, string attachment)
        {
            if (target.Name != "Update" && target.Name != "LateUpdate")
            {
                inputs.Keys.RemoveWhere(key => key < KeyCode.Mouse0 || key > KeyCode.Mouse6);
                inputs.Keys.Add(KeyCode.Mouse0);
                if (target.Name.StartsWith("OnPointer", StringComparison.Ordinal))
                {
                    inputs.Keys.Add(KeyCode.Mouse1);
                    inputs.Keys.Add(KeyCode.Mouse2);
                }
            }
            foreach (var key in inputs.Keys)
            for (int mods = 0; mods < 8; mods++)
            {
                if ((mods & ~inputs.Modifiers) != 0) continue;
                for (int variant = 0; variant < (inputs.KeyUp ? 4 : 2); variant++)
                {
                    var gesture = new Gesture { Target = target, Key = key, Modifiers = mods, Selected = (variant & 1) != 0, Release = variant >= 2, Attachment = attachment };
                    Gestures[gesture.Id] = gesture;
                }
            }
        }

        // Independently attached behaviours need no Harmony annotation. Inspect only components
        // that actually live on this hand or its slots, and carry their identity to the worker.
        private static readonly HashSet<string> Components = new HashSet<string>();
        private static int sceneHand;
        private static readonly HashSet<Assembly> ComponentAssemblies = new HashSet<Assembly>();
        private static void DiscoverAttached()
        {
            var manager = SingletonBehavior<BattleManagerUI>.Instance;
            var hand = manager == null ? null : manager.ui_unitCardsInHand;
            if (hand == null) return;
            foreach (var component in hand.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null) continue;
                var type = component.GetType();
                if (type.Assembly == typeof(BattleUnitModel).Assembly || type.Assembly == typeof(InteractionDiscovery).Assembly ||
                    type.Assembly.GetName().Name.StartsWith("Unity", StringComparison.Ordinal)) continue;
                BattleDiceCardUI card = null;
                for (var parent = component.transform; parent != null && parent != hand.transform; parent = parent.parent)
                {
                    card = parent.GetComponent<BattleDiceCardUI>();
                    if (card != null) break;
                }
                var location = card == null ? (component.gameObject == hand.gameObject ? "hand" : "handChild")
                    : (component.gameObject == card.gameObject ? "card" : "cardChild");
                RegisterComponent(type, DescribeComponent(component, location));
            }
            // A few mods use a separate scene input controller. Only consider an enabled
            // component from an assembly referencing the game. Both a hand read and a
            // real input poll in its call graph are required before installing any shim.
            if (sceneHand == hand.GetInstanceID()) return;
            sceneHand = hand.GetInstanceID();
            if (ComponentAssemblies.Count == 0)
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic &&
                    a != typeof(InteractionDiscovery).Assembly && a != typeof(BattleUnitModel).Assembly &&
                    !a.GetName().Name.StartsWith("Assembly-CSharp", StringComparison.Ordinal)))
                    if (a.GetReferencedAssemblies().Any(r => r.Name == typeof(BattleUnitModel).Assembly.GetName().Name)) ComponentAssemblies.Add(a);
            foreach (var component in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
            {
                if (component == null || !component.isActiveAndEnabled || !ComponentAssemblies.Contains(component.GetType().Assembly) ||
                    component.transform.IsChildOf(hand.transform)) continue;
                RegisterComponent(component.GetType(), DescribeComponent(component, "scene"));
            }
        }

        private static string DescribeComponent(MonoBehaviour component, string where)
        {
            // Serialized inspector bindings are frequently instance fields, not literals.
            foreach (var field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(f => f.FieldType == typeof(KeyCode)).OrderBy(f => f.Name, StringComparer.Ordinal))
                where += ";" + field.Name + "=" + (int)(KeyCode)field.GetValue(component);
            return where;
        }

        private static Dictionary<string, KeyCode> ComponentKeys(string description)
        {
            var fields = new Dictionary<string, KeyCode>();
            foreach (var item in description.Split(';').Skip(1))
            {
                var nv = item.Split('=');
                if (nv.Length == 2 && int.TryParse(nv[1], out int value)) fields[nv[0]] = (KeyCode)value;
            }
            return fields;
        }

        private static void RegisterComponent(Type type, string location)
        {
            if (type == null || type.IsAbstract || !typeof(MonoBehaviour).IsAssignableFrom(type) || !Components.Add(type.AssemblyQualifiedName + location)) return;
            bool scene = location.Split(';')[0] == "scene";
            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                bool update = method.Name == "Update" || method.Name == "LateUpdate";
                bool pointer = method.Name == "OnPointerDown" || method.Name == "OnPointerUp" || method.Name == "OnPointerClick";
                if (!update && !pointer || method.ReturnType != typeof(void)) continue;
                if (scene && !update) continue;
                var pars = method.GetParameters();
                if (update ? pars.Length != 0 : (pars.Length != 1 || pars[0].ParameterType != typeof(PointerEventData))) continue;
                try
                {
                    var inputs = new Inputs();
                    foreach (var pair in ComponentKeys(location)) inputs.BoundKeys.Add(pair.Key, pair.Value);
                    Scan(new HashSet<Assembly> { type.Assembly }, inputs, new Queue<MethodInfo>(new[] { method }));
                    if (scene && !inputs.HandAccess) continue;
                    if (update ? !inputs.Poll : !inputs.ModelWrite && !inputs.Poll) continue;
                    foreach (var callback in inputs.Adapt) Instrument(callback);
                    AddGestures(method, inputs, location);
                }
                catch (Exception e) { Debug.LogWarning("[BEPFTU.SimulationBattle] Could not inspect component " + type + ": " + e.GetBaseException().Message); }
            }
        }

        private static void ImportComponent(string key)
        {
            if (key == null || !key.StartsWith("component|", StringComparison.Ordinal)) return;
            var parts = key.Split('|');
            if (parts.Length != 4) return;
            string loc = parts[1].Split(';')[0];
            if (loc == "hand" || loc == "handChild" || loc == "card" || loc == "cardChild" || loc == "scene")
                RegisterComponent(Type.GetType(parts[2], false), parts[1]);
        }

        private static void Record(Inputs inputs, CodeInstruction value, bool mouse, bool primaryModifier = false)
        {
            int number;
            if (value.opcode == OpCodes.Ldstr)
            {
                if (!Enum.TryParse((string)value.operand, true, out KeyCode parsed)) return;
                number = (int)parsed;
            }
            else if (value.opcode == OpCodes.Ldc_I4 || value.opcode == OpCodes.Ldc_I4_S)
                number = Convert.ToInt32(value.operand);
            else if (value.opcode.Value >= OpCodes.Ldc_I4_0.Value && value.opcode.Value <= OpCodes.Ldc_I4_8.Value)
                number = value.opcode.Value - OpCodes.Ldc_I4_0.Value;
            else if (value.opcode == OpCodes.Ldsfld && value.operand is FieldInfo f && f.FieldType == typeof(KeyCode))
                number = (int)(KeyCode)f.GetValue(null);
            else if (value.opcode == OpCodes.Ldfld && value.operand is FieldInfo field && field.FieldType == typeof(KeyCode) &&
                inputs.BoundKeys.TryGetValue(field.Name, out var binding)) number = (int)binding;
            else return;
            var key = mouse ? (KeyCode)((int)KeyCode.Mouse0 + number) : (KeyCode)number;
            if (!Enum.IsDefined(typeof(KeyCode), key) || key == KeyCode.None) return;
            int modifier = Modifier(key);
            if (modifier != 0 && !primaryModifier) inputs.Modifiers |= modifier;
            else inputs.Keys.Add(key);
        }

        private static int Modifier(KeyCode key)
        {
            if (key == KeyCode.LeftShift || key == KeyCode.RightShift) return 1;
            if (key == KeyCode.LeftControl || key == KeyCode.RightControl) return 2;
            if (key == KeyCode.LeftAlt || key == KeyCode.RightAlt) return 4;
            return 0;
        }

        private static void Instrument(MethodInfo target)
        {
            if (!Instrumented.Add(target)) return;
            var transpiler = new HarmonyMethod(typeof(InteractionDiscovery), nameof(Rewrite)) { priority = Priority.Last };
            var patch = Harmony.GetPatchInfo(target);
            if (patch != null) transpiler.after = patch.Owners.Where(x => x != PatchId).ToArray();
            Patcher.Patch(target, transpiler: transpiler);
        }

        private static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, MethodBase original, ILGenerator generator)
        {
            bool native = original.DeclaringType == typeof(BattleUnitCardsInHandUI) || original.DeclaringType == typeof(BattleDiceCardUI);
            if (native && original.Name != "Update")
            {
                var normal = generator.DefineLabel();
                yield return CodeInstruction.Call(typeof(InteractionDiscovery), nameof(IsVirtual));
                yield return new CodeInstruction(OpCodes.Brfalse, normal);
                yield return new CodeInstruction(OpCodes.Ret);
                yield return new CodeInstruction(OpCodes.Nop).WithLabels(normal);
            }
            foreach (var instruction in instructions)
            {
                var replacement = Replacement(instruction, native);
                if (replacement != null) { instruction.opcode = OpCodes.Call; instruction.operand = replacement; }
                yield return instruction;
            }
        }

        private static MethodInfo Replacement(CodeInstruction ins, bool native)
        {
            if (ins.opcode == OpCodes.Ldfld && ins.operand is FieldInfo f && f.DeclaringType == typeof(BattleUnitModel) && f.Name == "faction")
                return typeof(InteractionDiscovery).Method(nameof(Perspective));
            if ((ins.opcode != OpCodes.Call && ins.opcode != OpCodes.Callvirt) || !(ins.operand is MethodInfo call)) return null;
            string name = null;
            if (call.DeclaringType == typeof(Input))
            {
                string input = call.Name;
                if (input == "get_mousePosition") name = nameof(MousePosition);
                else if (input == "GetMouseButtonDown" && native) name = nameof(StockMouseDown);
                else if (input == "GetKeyDown" && native) name = nameof(StockKeyDown);
                else if (input == "GetKey" || input == "GetKeyDown" || input == "GetKeyUp" ||
                    input == "GetMouseButton" || input == "GetMouseButtonDown" || input == "GetMouseButtonUp") name = input;
                if (name != null) return AccessTools.DeclaredMethod(typeof(InteractionDiscovery), name, call.GetParameters().Select(p => p.ParameterType).ToArray());
            }
            else if (call.DeclaringType == typeof(SingletonBehavior<BattleManagerUI>) && call.Name == "get_Instance") name = nameof(Manager);
            else if (call.DeclaringType == typeof(StageController) && call.Name == "get_Phase") name = nameof(Phase);
            else if (call.DeclaringType == typeof(EventSystem) && call.Name == "get_current") name = nameof(Events);
            else if (call.DeclaringType == typeof(EventSystem) && call.Name == "RaycastAll") name = nameof(Raycast);
            return name == null ? null : AccessTools.DeclaredMethod(typeof(InteractionDiscovery), name);
        }
    }
}
