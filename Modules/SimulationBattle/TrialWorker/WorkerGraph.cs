using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    // A snapshot of managed battle state for a local, separately initialized game player.
    // No serialization callbacks or mod constructors run in the player's game. References
    // in all roots share one table, including cards also held in a unit's hand or slot.
    internal static class WorkerGraph
    {
        private const int Magic = 0x42504731;
        private const int MaxItems = 1000000, MaxDepth = 384;
        private enum Tag : byte
        {
            Null = 0, Ref = 20, Object, Struct, Enum, Array, List, Queue, Stack, Map, Set, View, Type, Assembly, Date, WeakMap
        }

        private sealed class Identity : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object a) => RuntimeHelpers.GetHashCode(a);
        }

        private sealed class Shape
        {
            internal FieldInfo[] Fields;
            internal Tag Kind;
            internal PropertyInfo Comparer;
            internal Type ComparerType;
            internal MethodInfo Insert;
            internal bool Omit;
        }

        private static readonly Dictionary<Type, Shape> Shapes = new Dictionary<Type, Shape>();
        private static readonly Dictionary<string, Type> ResolvedTypes = new Dictionary<string, Type>(StringComparer.Ordinal);
        private static readonly List<GameObject> Views = new List<GameObject>();
        private static readonly FieldInfo BaseModel = typeof(BattleObjectView).GetField("_baseModel", BindingFlags.NonPublic | BindingFlags.Instance);

        internal static bool IsDataCollection(Type definition)
        {
            return definition == typeof(Dictionary<,>) || definition == typeof(SortedDictionary<,>) ||
                definition == typeof(HashSet<>) || definition == typeof(SortedSet<>) || definition == typeof(List<>) ||
                definition == typeof(Stack<>) || definition == typeof(Queue<>) || definition == typeof(ConditionalWeakTable<,>);
        }

        internal static bool SupportsManagedType(Type type) => !GetShape(type).Omit;

        internal static void Write(Stream stream, object[] roots, ICollection<string> omissions = null, IList<FieldInfo> staticFields = null)
        {
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(Magic);
                var graph = new Writer(writer, omissions, roots, staticFields);
                graph.Value(roots, 0);
                graph.WriteWeakEntries();
            }
        }

        internal static object[] Read(Stream stream, Action<List<object>> onRead = null)
        {
            using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
            {
                if (reader.ReadInt32() != Magic) throw new InvalidDataException("Unexpected combat snapshot format.");
                var graph = new Reader(reader);
                int start = Views.Count;
                try
                {
                    var roots = graph.Value(0) as object[];
                    if (roots == null) throw new InvalidDataException("Missing combat snapshot roots.");
                    if (graph.HasWeakTables) graph.ReadWeakEntries();
                    foreach (var fill in graph.Rehash) fill();
                    onRead?.Invoke(graph.Nodes);
                    return roots;
                }
                catch
                {
                    if (Views.Count > start) ReleaseViews(start);
                    throw;
                }
            }
        }

        // Call after each worker trial on the Unity thread. Inactive placeholders never
        // receive Start/Update and never need scene assets or the real unit's GameObject.
        internal static void ReleaseViews() => ReleaseViews(0);

        private static void ReleaseViews(int start)
        {
            for (int i = Views.Count - 1; i >= start; --i)
            {
                if (Views[i] != null) UnityEngine.Object.DestroyImmediate(Views[i]);
                Views.RemoveAt(i);
            }
        }

        private static Shape GetShape(Type type)
        {
            Shape shape;
            if (Shapes.TryGetValue(type, out shape)) return shape;
            shape = new Shape();
            Type generic = type.IsGenericType ? type.GetGenericTypeDefinition() : null;
            if (typeof(BattleUnitView).IsAssignableFrom(type)) shape.Kind = Tag.View;
            else if (type.IsArray) shape.Kind = Tag.Array;
            else if (generic == typeof(List<>)) shape.Kind = Tag.List;
            else if (generic == typeof(Stack<>)) shape.Kind = Tag.Stack;
            else if (generic == typeof(Queue<>)) shape.Kind = Tag.Queue;
            else if (generic == typeof(Dictionary<,>) || generic == typeof(SortedDictionary<,>)) shape.Kind = Tag.Map;
            else if (generic == typeof(HashSet<>) || generic == typeof(SortedSet<>)) shape.Kind = Tag.Set;
            else if (generic == typeof(ConditionalWeakTable<,>)) shape.Kind = Tag.WeakMap;
            else if (Unsupported(type)) shape.Omit = true;
            else
            {
                shape.Kind = type.IsValueType ? Tag.Struct : Tag.Object;
                var fields = new List<FieldInfo>();
                for (var t = type; t != null && t != typeof(object); t = t.BaseType)
                    fields.AddRange(t.GetFields(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        .Where(f => !f.FieldType.IsPointer && !f.FieldType.IsByRef && !SkipField(f))
                        .OrderBy(f => f.Name, StringComparer.Ordinal));
                shape.Fields = fields.ToArray();
            }
            if (shape.Kind == Tag.Map || shape.Kind == Tag.Set)
            {
                shape.Comparer = type.GetProperty("Comparer");
                shape.ComparerType = shape.Comparer.PropertyType;
            }
            if (shape.Kind == Tag.Set || shape.Kind == Tag.Queue || shape.Kind == Tag.Stack)
            {
                var method = shape.Kind == Tag.Set ? "Add" : shape.Kind == Tag.Queue ? "Enqueue" : "Push";
                shape.Insert = type.GetMethod(method, new[] { type.GetGenericArguments()[0] });
            }
            Shapes.Add(type, shape);
            return shape;
        }

        private static bool SkipField(FieldInfo field)
        {
            // The game constructs a fresh result log for the current clash. Previous
            // presentation callbacks, and mod initializers already executed, are not inputs.
            return field.DeclaringType == typeof(BattleUnitModel) && field.Name == "battleCardResultLog" ||
                field.DeclaringType == typeof(AssemblyManager) && field.Name == "_initializer" ||
                field.DeclaringType == typeof(StageController) && field.Name == "onChangePhase";
        }

        private static bool Unsupported(Type t)
        {
            if (t == typeof(IntPtr) || t == typeof(UIntPtr) || t.IsPointer || typeof(Delegate).IsAssignableFrom(t) ||
                typeof(UnityEngine.Object).IsAssignableFrom(t) || typeof(MemberInfo).IsAssignableFrom(t) ||
                typeof(MarshalByRefObject).IsAssignableFrom(t) || typeof(SafeHandle).IsAssignableFrom(t) ||
                typeof(System.Threading.Tasks.Task).IsAssignableFrom(t) || typeof(System.Threading.Thread).IsAssignableFrom(t) ||
                typeof(Stream).IsAssignableFrom(t) || typeof(IEnumerator).IsAssignableFrom(t)) return true;
            if (!t.IsValueType && t.GetMethod("Finalize", BindingFlags.Instance | BindingFlags.NonPublic, null,
                Type.EmptyTypes, null)?.DeclaringType != typeof(object))
                return true;
            // Mono uses native-backed managed wrappers for these classes (e.g. AnimationCurve).
            if (!t.IsValueType && (t.Namespace ?? "").StartsWith("UnityEngine", StringComparison.Ordinal)) return true;
            return false;
        }

        private sealed class Writer
        {
            private readonly BinaryWriter output;
            private readonly ICollection<string> omissions;
            private readonly object[] roots;
            private readonly IList<FieldInfo> staticFields;
            private FieldInfo currentStatic;
            private readonly Dictionary<object, int> references = new Dictionary<object, int>(new Identity());
            private readonly List<object> orderedReferences = new List<object>();
            private readonly Dictionary<Type, int> types = new Dictionary<Type, int>();
            private readonly List<TrialWeakTable> weak = new List<TrialWeakTable>();
            internal Writer(BinaryWriter writer, ICollection<string> omissions, object[] roots, IList<FieldInfo> staticFields)
            {
                output = writer;
                this.omissions = omissions;
                this.roots = roots;
                this.staticFields = staticFields;
            }

            private void TypeId(Type t)
            {
                int id;
                if (types.TryGetValue(t, out id)) { output.Write(id); return; }
                id = types.Count;
                types.Add(t, id);
                output.Write(~id);
                output.Write(t.AssemblyQualifiedName ?? throw new InvalidDataException("Anonymous runtime type: " + t));
            }

            // Transfer only weak-map entries whose keys already belong to the live battle graph.
            // Values can introduce further keys or tables, including source die XML on nested recipes.
            internal void WriteWeakEntries()
            {
                if (weak.Count == 0) return;
                int size;
                do
                {
                    size = orderedReferences.Count;
                    for (int i = 0; i < weak.Count; i++)
                    {
                        var table = weak[i];
                        while (table.NextKey < orderedReferences.Count)
                        {
                            int keyId = table.NextKey++;
                            if (!table.Find(orderedReferences[keyId], out var value)) continue;
                            output.Write(references[table.Instance]);
                            output.Write(keyId);
                            Value(value, 0);
                        }
                    }
                } while (size != orderedReferences.Count);
                output.Write(-1);
            }

            internal void Value(object value, int depth)
            {
                if (depth > MaxDepth) throw new InvalidDataException("Combat snapshot nesting limit exceeded.");
                if (value == null) { output.Write((byte)Tag.Null); return; }
                if (value is Type) { output.Write((byte)Tag.Type); TypeId((Type)value); return; }
                if (value is Assembly) { output.Write((byte)Tag.Assembly); output.Write(((Assembly)value).FullName); return; }
                Type type = value.GetType();
                if (type.IsEnum)
                {
                    output.Write((byte)Tag.Enum); TypeId(type);
                    Value(Convert.ChangeType(value, Enum.GetUnderlyingType(type)), depth + 1); return;
                }
                TypeCode code = Type.GetTypeCode(type);
                if (code == TypeCode.DateTime)
                {
                    output.Write((byte)Tag.Date); output.Write(((DateTime)value).ToBinary()); return;
                }
                if (code != TypeCode.Object)
                {
                    output.Write((byte)code);
                    switch (code)
                    {
                        case TypeCode.Boolean: output.Write((bool)value); return;
                        case TypeCode.Char: output.Write((ushort)(char)value); return;
                        case TypeCode.Byte: output.Write((byte)value); return;
                        case TypeCode.SByte: output.Write((sbyte)value); return;
                        case TypeCode.Int16: output.Write((short)value); return;
                        case TypeCode.UInt16: output.Write((ushort)value); return;
                        case TypeCode.Int32: output.Write((int)value); return;
                        case TypeCode.UInt32: output.Write((uint)value); return;
                        case TypeCode.Int64: output.Write((long)value); return;
                        case TypeCode.UInt64: output.Write((ulong)value); return;
                        case TypeCode.Single: output.Write((float)value); return;
                        case TypeCode.Double: output.Write((double)value); return;
                        case TypeCode.Decimal: output.Write((decimal)value); return;
                        case TypeCode.String: output.Write((string)value); return;
                        case TypeCode.DBNull: return;
                        default: throw new InvalidDataException("Unknown scalar " + type);
                    }
                }
                var shape = GetShape(type);
                if (shape.Omit || (shape.Kind == Tag.View && IsDestroyedView((BattleUnitView)value)))
                {
                    if (omissions != null)
                    {
                        string name = type.FullName ?? type.Name;
                        if (currentStatic != null)
                            name = "MODの静的状態 " + currentStatic.DeclaringType.FullName + "." + currentStatic.Name + "（" + type.Name + " を省略）";
                        if (!omissions.Contains(name)) omissions.Add(name);
                    }
                    output.Write((byte)Tag.Null); return;
                }
                if (!type.IsValueType)
                {
                    int id;
                    if (references.TryGetValue(value, out id)) { output.Write((byte)Tag.Ref); output.Write(id); return; }
                    if (references.Count >= MaxItems) throw new InvalidDataException("Combat snapshot object limit exceeded.");
                    references.Add(value, references.Count);
                    orderedReferences.Add(value);
                }
                output.Write((byte)shape.Kind);
                TypeId(type);
                if (shape.Kind == Tag.View)
                {
                    WriteView((BattleUnitView)value, depth);
                }
                else if (shape.Kind == Tag.WeakMap) weak.Add(TrialWeakTable.For(value));
                else if (shape.Kind == Tag.Array)
                {
                    var arr = (Array)value;
                    Count(arr.Length);
                    for (int i = 0; i < arr.Rank; i++) { output.Write(arr.GetLowerBound(i)); output.Write(arr.GetLength(i)); }
                    if (value is byte[]) output.Write((byte[])value);
                    else if (ReferenceEquals(arr, roots) && staticFields != null)
                    {
                        int first = roots.Length - staticFields.Count;
                        for (int i = 0; i < roots.Length; i++)
                        {
                            currentStatic = i < first ? null : staticFields[i - first];
                            Value(roots[i], depth + 1);
                        }
                        currentStatic = null;
                    }
                    else foreach (var item in arr) Value(item, depth + 1);
                }
                else if (shape.Kind == Tag.Map || shape.Kind == Tag.Set || shape.Kind == Tag.List ||
                    shape.Kind == Tag.Queue || shape.Kind == Tag.Stack)
                {
                    int n = value is ICollection ? ((ICollection)value).Count : (int)type.GetProperty("Count").GetValue(value, null);
                    Count(n); output.Write(n);
                    if (shape.Comparer != null) Value(shape.Comparer.GetValue(value, null), depth + 1);
                    if (shape.Kind == Tag.Map)
                    {
                        foreach (DictionaryEntry entry in (IDictionary)value) { Value(entry.Key, depth + 1); Value(entry.Value, depth + 1); }
                    }
                    else foreach (var item in (IEnumerable)value) Value(item, depth + 1);
                }
                else
                {
                    foreach (var f in shape.Fields) Value(f.GetValue(value), depth + 1);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool IsDestroyedView(BattleUnitView view) => view == null;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void WriteView(BattleUnitView view, int depth)
            {
                Vector3 p = view.WorldPosition;
                output.Write(p.x); output.Write(p.y); output.Write(p.z);
                Value(view.model, depth + 1);
            }
        }

        private static int Count(int size)
        {
            if (size < 0 || size > MaxItems) throw new InvalidDataException("Combat snapshot collection limit exceeded: " + size);
            return size;
        }

        private sealed class Reader
        {
            internal readonly List<Action> Rehash = new List<Action>();
            private readonly BinaryReader input;
            private readonly List<Type> types = new List<Type>();
            private readonly List<object> references = new List<object>();
            private readonly Dictionary<string, Assembly> loaded;
            internal List<object> Nodes => references;
            internal bool HasWeakTables { get; private set; }

            internal void ReadWeakEntries()
            {
                int table;
                while ((table = input.ReadInt32()) >= 0)
                {
                    var target = references[table];
                    var key = references[input.ReadInt32()];
                    var value = Value(0);
                    target.GetType().GetMethod("Add").Invoke(target, new[] { key, value });
                }
            }
            internal Reader(BinaryReader input)
            {
                this.input = input;
                loaded = AppDomain.CurrentDomain.GetAssemblies().GroupBy(a => a.FullName).ToDictionary(g => g.Key, g => g.First());
            }

            private Assembly Loaded(AssemblyName name)
            {
                Assembly assembly;
                if (loaded.TryGetValue(name.FullName, out assembly)) return assembly;
                // The worker's AssemblyResolve handler knows the active game's mod DLL
                // paths, including packages with buff classes but no registered card script.
                assembly = Assembly.Load(name);
                if (assembly.FullName != name.FullName) throw new InvalidDataException("Mismatched worker assembly: " + name.FullName);
                loaded.Add(name.FullName, assembly);
                return assembly;
            }

            private Type TypeId()
            {
                int id = input.ReadInt32();
                if (id >= 0) return types[id];
                if (~id != types.Count) throw new InvalidDataException("Invalid combat snapshot type ID.");
                var name = input.ReadString();
                Type type;
                if (!ResolvedTypes.TryGetValue(name, out type))
                {
                    type = Type.GetType(name, Loaded, null, true);
                    ResolvedTypes.Add(name, type);
                }
                types.Add(type);
                return type;
            }

            internal object Value(int depth)
            {
                if (depth > MaxDepth) throw new InvalidDataException("Combat snapshot nesting limit exceeded.");
                byte tag = input.ReadByte();
                switch ((Tag)tag)
                {
                    case Tag.Null: return null;
                    case Tag.Ref: return references[input.ReadInt32()];
                    case Tag.Type: return TypeId();
                    case Tag.Assembly: return Loaded(new AssemblyName(input.ReadString()));
                    case Tag.Enum: return Enum.ToObject(TypeId(), Value(depth + 1));
                    case Tag.Date: return DateTime.FromBinary(input.ReadInt64());
                }
                if (tag < (int)Tag.Ref)
                {
                    switch ((TypeCode)tag)
                    {
                        case TypeCode.DBNull: return DBNull.Value;
                        case TypeCode.Boolean: return input.ReadBoolean();
                        case TypeCode.Char: return (char)input.ReadUInt16();
                        case TypeCode.Byte: return input.ReadByte();
                        case TypeCode.SByte: return input.ReadSByte();
                        case TypeCode.Int16: return input.ReadInt16();
                        case TypeCode.UInt16: return input.ReadUInt16();
                        case TypeCode.Int32: return input.ReadInt32();
                        case TypeCode.UInt32: return input.ReadUInt32();
                        case TypeCode.Int64: return input.ReadInt64();
                        case TypeCode.UInt64: return input.ReadUInt64();
                        case TypeCode.Single: return input.ReadSingle();
                        case TypeCode.Double: return input.ReadDouble();
                        case TypeCode.Decimal: return input.ReadDecimal();
                        case TypeCode.String: return input.ReadString();
                        default: throw new InvalidDataException("Invalid combat snapshot scalar.");
                    }
                }
                Type type = TypeId();
                var shape = GetShape(type);
                if (shape.Omit || tag != (byte)shape.Kind) throw new InvalidDataException("Unexpected combat node " + type);
                if (shape.Kind == Tag.Array) return ArrayValue(type, depth);
                if (shape.Kind == Tag.View) return ReadView(depth);
                if (shape.Kind == Tag.WeakMap)
                {
                    var table = Activator.CreateInstance(type);
                    references.Add(table);
                    HasWeakTables = true;
                    return table;
                }
                if (shape.Kind == Tag.Object || shape.Kind == Tag.Struct)
                {
                    var value = FormatterServices.GetUninitializedObject(type);
                    if (!type.IsValueType) references.Add(value);
                    foreach (var field in shape.Fields)
                    {
                        var fieldValue = Value(depth + 1);
                        if (fieldValue != null) field.SetValue(value, fieldValue);
                    }
                    return value;
                }
                int n = Count(input.ReadInt32());
                object collection = shape.Comparer == null ? Activator.CreateInstance(type) : FormatterServices.GetUninitializedObject(type);
                references.Add(collection);
                if (shape.Comparer != null)
                {
                    // A custom comparer can refer back to its dictionary. Publish the final
                    // identity before reading it, then initialize with the BCL constructor.
                    var comparer = Value(depth + 1);
                    var initialized = type.GetConstructor(new[] { shape.ComparerType }).Invoke(new[] { comparer });
                    for (var t = type; t != null; t = t.BaseType)
                    foreach (var f in t.GetFields(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                        f.SetValue(collection, f.GetValue(initialized));
                }
                if (shape.Kind == Tag.Map)
                {
                    var entries = new DictionaryEntry[n];
                    for (int i = 0; i < n; i++) entries[i] = new DictionaryEntry(Value(depth + 1), Value(depth + 1));
                    Rehash.Add(() => { foreach (var entry in entries) if (entry.Key != null) ((IDictionary)collection).Add(entry.Key, entry.Value); });
                }
                else if (shape.Kind == Tag.List)
                {
                    var list = (IList)collection;
                    for (int i = 0; i < n; i++) list.Add(Value(depth + 1));
                }
                else
                {
                    object[] items = new object[n];
                    for (int i = 0; i < n; i++) items[i] = Value(depth + 1);
                    if (shape.Kind == Tag.Stack) Array.Reverse(items);
                    Action fill = () => { foreach (var item in items) shape.Insert.Invoke(collection, new[] { item }); };
                    if (shape.Kind == Tag.Set) Rehash.Add(fill); else fill();
                }
                return collection;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private BattleUnitView ReadView(int depth)
            {
                var go = new GameObject("Sparring trial unit");
                go.SetActive(false);
                Views.Add(go);
                var view = go.AddComponent<BattleUnitView>();
                references.Add(view);
                view.enabled = false;
                go.transform.position = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                view.camRotationFollower = view.characterRotationCenter = view.characterTranslationCenter = go.transform;
                view.atkTextRoot = view.atkEffectRoot = view.damageTextEffectRoot = view.soundRoot = go.transform;
                view.model = (BattleUnitModel)Value(depth + 1);
                BaseModel?.SetValue(view, view.model);
                return view;
            }

            private Array ArrayValue(Type type, int depth)
            {
                int rank = type.GetArrayRank();
                var sizes = new int[rank];
                var lower = new int[rank];
                long count = 1;
                for (int i = 0; i < rank; i++)
                {
                    lower[i] = input.ReadInt32();
                    sizes[i] = Count(input.ReadInt32());
                    count *= sizes[i];
                    if (count > MaxItems) throw new InvalidDataException("Combat snapshot array limit exceeded.");
                }
                var element = type.GetElementType();
                var array = rank == 1 && lower[0] == 0 ? Array.CreateInstance(element, sizes[0]) : Array.CreateInstance(element, sizes, lower);
                references.Add(array);
                if (array is byte[])
                {
                    byte[] bytes = (byte[])array;
                    int pos = 0;
                    while (pos < bytes.Length)
                    {
                        int read = input.Read(bytes, pos, bytes.Length - pos);
                        if (read <= 0) throw new EndOfStreamException();
                        pos += read;
                    }
                }
                else if (rank == 1)
                {
                    for (int i = 0; i < count; i++) array.SetValue(Value(depth + 1), i + lower[0]);
                }
                else
                {
                    var pos = (int[])lower.Clone();
                    for (int i = 0; i < count; i++)
                    {
                        array.SetValue(Value(depth + 1), pos);
                        for (int j = rank - 1; j >= 0; j--)
                        {
                            if (++pos[j] - lower[j] < sizes[j]) break;
                            pos[j] = lower[j];
                        }
                    }
                }
                return array;
            }
        }
    }
}
