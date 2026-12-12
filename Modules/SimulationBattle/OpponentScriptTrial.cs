using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BEPFTU.SimulationBattle
{
    // Read the installed ability's actual instructions. Calls that can be represented by
    // the planning model operate on value tokens. An unsupported call abandons the entire
    // trial, including earlier changes; arbitrary mod code never receives a live unit here.
    internal sealed class OpponentScriptTrial
    {
        private enum Token { Ability, Owner, Card, Hand, Slots, Break }
        private readonly HandActionState start;
        private int light, stagger, draws, budget = 384;
        private bool exile;
        private static readonly FieldInfo Registry = AccessTools.Field(typeof(AssemblyManager), "_diceCardSelfAbilityDict");
        private static readonly FieldInfo Entries = AccessTools.Field(Registry.FieldType, "_dict");
        private static readonly Dictionary<MethodInfo, List<CodeInstruction>> Programs = new Dictionary<MethodInfo, List<CodeInstruction>>();

        private OpponentScriptTrial(HandActionState state, int cost)
        {
            start = state;
            light = state.Light - cost;
            stagger = state.Stagger;
        }

        internal static bool TryBurn(string[] scripts, HandActionState state, int cost, out HandActionEffect effect)
        {
            effect = null;
            var trial = new OpponentScriptTrial(state, cost);
            var registry = Entries.GetValue(Registry.GetValue(Singleton<AssemblyManager>.Instance)) as IDictionary<string, Type>;
            if (registry == null) return false;
            try
            {
                foreach (string script in scripts ?? Array.Empty<string>())
                {
                    if (!registry.TryGetValue(script, out var type)) return false;
                    var method = AccessTools.Method(type, "OnIncinerate");
                    if (method == null)
                    {
                        method = AccessTools.Method(type, "OnUseCard");
                        trial.Run(method, new object[] { Token.Ability }, 0);
                    }
                    else trial.Run(method, new object[] { Token.Ability, Token.Owner, Token.Card }, 0);
                }
            }
            catch (NotSupportedException) { return false; }
            // Unrecognized stack/control-flow shapes belong in the independent Unity worker.
            catch (InvalidOperationException) { return false; }
            catch (InvalidCastException) { return false; }
            catch (ArgumentException) { return false; }
            effect = new HandActionEffect { Discard = true, Draw = trial.draws, Light = trial.light - state.Light,
                Stagger = trial.stagger - state.Stagger, Exile = trial.exile };
            return true;
        }

        private object Run(MethodInfo method, object[] arguments, int depth)
        {
            if (method == null || depth > 6 || method.GetMethodBody() == null) throw new NotSupportedException();
            if (!Programs.TryGetValue(method, out var code))
                Programs[method] = code = PatchProcessor.GetOriginalInstructions(method);
            var stack = new Stack<object>();
            var locals = new object[method.GetMethodBody().LocalVariables.Count];
            for (int pc = 0; pc < code.Count; pc++)
            {
                if (--budget <= 0) throw new NotSupportedException();
                var instruction = code[pc];
                var op = instruction.opcode;
                if (op == OpCodes.Ret) return method.ReturnType == typeof(void) ? null : stack.Pop();
                if (op == OpCodes.Nop) continue;
                if (op == OpCodes.Pop) { stack.Pop(); continue; }
                if (op == OpCodes.Dup) { stack.Push(stack.Peek()); continue; }
                if (op.Value >= OpCodes.Ldarg_0.Value && op.Value <= OpCodes.Ldarg_3.Value)
                    stack.Push(arguments[op.Value - OpCodes.Ldarg_0.Value]);
                else if (op.Value >= OpCodes.Ldloc_0.Value && op.Value <= OpCodes.Ldloc_3.Value)
                    stack.Push(locals[op.Value - OpCodes.Ldloc_0.Value]);
                else if (op.Value >= OpCodes.Stloc_0.Value && op.Value <= OpCodes.Stloc_3.Value)
                    locals[op.Value - OpCodes.Stloc_0.Value] = stack.Pop();
                else if (op.Value >= OpCodes.Ldc_I4_M1.Value && op.Value <= OpCodes.Ldc_I4_8.Value)
                    stack.Push(op.Value - OpCodes.Ldc_I4_0.Value);
                else if (op == OpCodes.Ldc_I4 || op == OpCodes.Ldc_I4_S) stack.Push(Convert.ToInt32(instruction.operand));
                else if (op == OpCodes.Ldfld) stack.Push(Field((FieldInfo)instruction.operand, stack.Pop()));
                else if (op == OpCodes.Call || op == OpCodes.Callvirt)
                {
                    var callee = instruction.operand as MethodInfo;
                    if (callee == null) throw new NotSupportedException();
                    var values = new object[callee.GetParameters().Length + (callee.IsStatic ? 0 : 1)];
                    for (int i = values.Length - 1; i >= 0; i--) values[i] = stack.Pop();
                    var result = Call(callee, values, method, depth);
                    if (callee.ReturnType != typeof(void)) stack.Push(result);
                }
                else if (op == OpCodes.Div || op == OpCodes.Add || op == OpCodes.Sub || op == OpCodes.Mul || op == OpCodes.Cgt || op == OpCodes.Clt)
                {
                    int b = Number(stack.Pop()), a = Number(stack.Pop());
                    if (op == OpCodes.Div && b == 0) throw new NotSupportedException();
                    stack.Push(op == OpCodes.Div ? a / b : op == OpCodes.Add ? a + b : op == OpCodes.Sub ? a - b :
                        op == OpCodes.Mul ? a * b : (op == OpCodes.Cgt ? a > b : a < b) ? 1 : 0);
                }
                else if (op.FlowControl == FlowControl.Branch || op.FlowControl == FlowControl.Cond_Branch)
                {
                    if (!TakeBranch(op, stack)) continue;
                    int target = code.FindIndex(ins => ins.labels.Contains((Label)instruction.operand));
                    if (target < 0) throw new NotSupportedException();
                    pc = target - 1;
                }
                else throw new NotSupportedException();
            }
            throw new NotSupportedException();
        }

        private static int Number(object value)
        {
            if (value is int n) return n;
            throw new NotSupportedException();
        }

        private static bool TakeBranch(OpCode op, Stack<object> stack)
        {
            if (op == OpCodes.Br || op == OpCodes.Br_S) return true;
            if (op == OpCodes.Brfalse || op == OpCodes.Brfalse_S) return Number(stack.Pop()) == 0;
            if (op == OpCodes.Brtrue || op == OpCodes.Brtrue_S) return Number(stack.Pop()) != 0;
            int b = Number(stack.Pop()), a = Number(stack.Pop());
            if (op == OpCodes.Ble || op == OpCodes.Ble_S) return a <= b;
            if (op == OpCodes.Blt || op == OpCodes.Blt_S) return a < b;
            if (op == OpCodes.Bge || op == OpCodes.Bge_S) return a >= b;
            if (op == OpCodes.Bgt || op == OpCodes.Bgt_S) return a > b;
            if (op == OpCodes.Beq || op == OpCodes.Beq_S) return a == b;
            throw new NotSupportedException();
        }

        private object Field(FieldInfo field, object instance)
        {
            if (Equals(instance, Token.Owner) && field.DeclaringType == typeof(BattleUnitModel))
            {
                switch (field.Name)
                {
                    case "allyCardDetail": return Token.Hand;
                    case "cardSlotDetail": return Token.Slots;
                    case "breakDetail": return Token.Break;
                }
            }
            if (Equals(instance, Token.Break) && field.Name == "breakGauge") return stagger;
            throw new NotSupportedException();
        }

        private object Call(MethodInfo method, object[] args, MethodInfo caller, int depth)
        {
            var type = method.DeclaringType;
            if (type == typeof(BattleAllyCardDetail) && Equals(args[0], Token.Hand))
            {
                if (method.Name == "DrawCards") { draws += Math.Max(0, Number(args[1])); return null; }
                if (method.Name == "ExhaustCardInHand" && Equals(args[1], Token.Card)) return Token.Card;
            }
            if (type == typeof(BattlePlayingCardSlotDetail) && Equals(args[0], Token.Slots))
            {
                if (method.Name == "GetMaxPlayPoint") return start.MaximumLight;
                if (method.Name == "get_PlayPoint") return light;
                if (method.Name == "RecoverPlayPoint" || method.Name == "RecoverPlayPointByCard")
                    return light = Math.Min(start.MaximumLight, Math.Max(0, light + Number(args[1])));
            }
            if (type == typeof(BattleUnitBreakDetail) && Equals(args[0], Token.Break) && method.Name == "LoseBreakGauge")
            {
                stagger = Math.Max(1, stagger - Math.Max(1, Number(args[1])));
                return null;
            }
            if (type.FullName == "BEPKeywordSet.Recollection_Runtime" && method.IsStatic)
            {
                if (method.Name == "RemoveFromSourcePiles" || method.Name == "Wait") { exile = true; return null; }
            }
            if (type == typeof(DiceCardSelfAbilityBase) && method.Name == "get_owner") return Token.Owner;
            // Small mod helpers such as RestoreLightAndDraw are themselves interpreted.
            if (type.Assembly == caller.DeclaringType.Assembly && !type.Assembly.Equals(typeof(BattleUnitModel).Assembly))
                return Run(method, args, depth + 1);
            throw new NotSupportedException();
        }
    }
}
