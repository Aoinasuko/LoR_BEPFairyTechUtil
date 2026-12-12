using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace BEPFTU.SimulationBattle
{
    internal static class WorkerStaticState
    {
        private const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
        private static readonly Dictionary<Type,bool> StaticRead = new Dictionary<Type,bool>();

        internal static void Capture(IEnumerable<Type> effects, List<FieldInfo> fields, List<object> roots, ICollection<string> omissions)
        {
            var visited = new HashSet<Type>();
            foreach (var effect in effects)
            for (var type = effect; type != null && IsMod(type) && !type.ContainsGenericParameters && visited.Add(type); type = type.BaseType)
            foreach (var field in type.GetFields(Static))
            {
                if (field.IsLiteral) continue;
                string why = null;
                try
                {
                    if (field.IsDefined(typeof(ThreadStaticAttribute), false)) why = "スレッド固有";
                    else if (!MayHoldState(field.FieldType)) why = "非対応の型";
                    else if (!SafeStaticRead(type)) why = "初期化処理が未確定";
                    else
                    {
                        object value = field.GetValue(null);
                        if (value != null && !MayHoldState(value.GetType())) why = "非対応の実行時型";
                        else { fields.Add(field); roots.Add(value); }
                    }
                }
                catch (Exception) { why = "読み取り不可"; }
                if (why != null)
                {
                    var reason = "MODの静的状態 " + type.FullName + "." + field.Name + "（" + why + "）";
                    if (!omissions.Contains(reason)) omissions.Add(reason);
                }
            }
        }

        private static bool IsMod(Type type)
        {
            string name = type.Assembly.GetName().Name;
            return type.Assembly != typeof(WorkerStaticState).Assembly && type.Assembly != typeof(StageController).Assembly && name != "mscorlib" && name != "System" &&
                !name.StartsWith("System.", StringComparison.Ordinal) && !name.StartsWith("Unity", StringComparison.Ordinal) &&
                !name.StartsWith("Mono.", StringComparison.Ordinal) && name != "0Harmony" && name != "netstandard";
        }

        private static bool MayHoldState(Type type)
        {
            if (typeof(UnityEngine.Object).IsAssignableFrom(type) || type.IsPointer || type.IsByRef ||
                type == typeof(IntPtr) || type == typeof(UIntPtr)) return false;
            if (typeof(Type).IsAssignableFrom(type) || typeof(Assembly).IsAssignableFrom(type)) return true;
            if (type.IsEnum || type.IsPrimitive || type == typeof(string) || type == typeof(decimal)) return true;
            if (type.IsArray) return MayHoldState(type.GetElementType());
            if (type.IsGenericType && WorkerGraph.IsDataCollection(type.GetGenericTypeDefinition()))
                return type.GetGenericArguments().All(MayHoldState);
            if (type == typeof(DateTime) || type == typeof(TimeSpan) || type == typeof(Guid) ||
                type == typeof(UnityEngine.Vector2) || type == typeof(UnityEngine.Vector3) || type == typeof(UnityEngine.Vector4) ||
                type == typeof(UnityEngine.Quaternion) || type == typeof(UnityEngine.Color) || type == typeof(UnityEngine.Color32)) return true;
            if (type == typeof(object) || type.IsInterface) return true;
            return (type.Assembly == typeof(StageController).Assembly || IsMod(type)) && WorkerGraph.SupportsManagedType(type);
        }

        private static bool SafeStaticRead(Type type)
        {
            bool safe;
            if (StaticRead.TryGetValue(type, out safe)) return safe;
            try { safe = HasDataInitializer(type); }
            catch (Exception) { safe = false; }
            StaticRead[type] = safe;
            return safe;
        }

        private static bool HasDataInitializer(Type type)
        {
            var init = type.TypeInitializer;
            if (init == null) return true;
            return AuditInitializer(init, true, 0);
        }

        // Whitelist data initialization only. In particular, reading an uninitialized
        // field must never execute a user hook, getter, helper call or static constructor
        // with external side effects in the live game.
        private static bool AuditInitializer(ConstructorInfo init, bool isStatic, int depth)
        {
            if (depth > 8) return false;
            var type = init.DeclaringType;
            byte[] il = init.GetMethodBody()?.GetILAsByteArray();
            if (il == null) return false;
            using (var r = new BinaryReader(new MemoryStream(il)))
            {
                while (r.BaseStream.Position < il.Length)
                {
                    int op = r.ReadByte();
                    if (op == OpCodes.Ret.Value) return r.BaseStream.Position == il.Length;
                    if (op == OpCodes.Nop.Value || op == OpCodes.Ldnull.Value ||
                        (op >= OpCodes.Ldc_I4_M1.Value && op <= OpCodes.Ldc_I4_8.Value)) continue;
                    if (op == OpCodes.Ldarg_0.Value && !isStatic) continue;
                    if (op == OpCodes.Ldc_I4_S.Value) r.ReadByte();
                    else if (op == OpCodes.Ldc_I4.Value || op == OpCodes.Ldc_R4.Value || op == OpCodes.Ldstr.Value) r.ReadInt32();
                    else if (op == OpCodes.Ldc_I8.Value || op == OpCodes.Ldc_R8.Value) r.ReadInt64();
                    else if (op == OpCodes.Stsfld.Value)
                    {
                        if (!isStatic || init.Module.ResolveField(r.ReadInt32()).DeclaringType != type) return false;
                    }
                    else if (op == OpCodes.Stfld.Value)
                    {
                        if (isStatic || init.Module.ResolveField(r.ReadInt32()).DeclaringType != type) return false;
                    }
                    else if (op == OpCodes.Call.Value)
                    {
                        var method = init.Module.ResolveMethod(r.ReadInt32());
                        if (isStatic || method.DeclaringType != typeof(object) || !method.IsConstructor ||
                            method.GetParameters().Length != 0) return false;
                    }
                    else if (op == OpCodes.Newobj.Value)
                    {
                        var ctor = init.Module.ResolveMethod(r.ReadInt32()) as ConstructorInfo;
                        if (ctor == null || ctor.GetParameters().Length != 0) return false;
                        var data = ctor.DeclaringType;
                        if (data.IsGenericType && WorkerGraph.IsDataCollection(data.GetGenericTypeDefinition())) continue;
                        if (!IsMod(data) || data.BaseType != typeof(object) || data.TypeInitializer != null ||
                            !MayHoldState(data) || !AuditInitializer(ctor, false, depth + 1)) return false;
                    }
                    else return false;
                }
                return false;
            }
        }

    }
}
