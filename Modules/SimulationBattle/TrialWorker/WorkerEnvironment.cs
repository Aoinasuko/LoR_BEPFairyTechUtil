using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using Mod;

namespace BEPFTU.SimulationBattle
{
    internal static class WorkerEnvironment
    {
        private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
            BindingFlags.Static | BindingFlags.DeclaredOnly;
        private static readonly string[] Kinds = { "Prefixes", "Postfixes", "Transpilers", "Finalizers", "ILManipulators" };

        internal static IEnumerable<XmlElement> Children(this XmlElement element, string name)
            => element.ChildNodes.OfType<XmlElement>().Where(child => child.Name == name);

        private static XmlElement Append(XmlElement parent, string name, params string[] attributes)
        {
            var child = parent.OwnerDocument.CreateElement(name);
            for (int i = 0; i < attributes.Length; i += 2) child.SetAttribute(attributes[i], attributes[i+1]);
            parent.AppendChild(child);
            return child;
        }

        internal static XmlElement Read(string path)
        {
            var doc = new XmlDocument { XmlResolver = null };
            doc.Load(path);
            return doc.DocumentElement;
        }

        internal static XmlElement Capture()
        {
            var doc = new XmlDocument();
            var env = doc.CreateElement("environment");
            doc.AppendChild(env);
            var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic))
            {
                try { if (File.Exists(assembly.Location)) paths[assembly.FullName] = assembly.Location; }
                catch (NotSupportedException) { }
            }
            // Some Workshop loaders load from bytes, leaving Assembly.Location empty.
            foreach (var mod in Singleton<ModContentManager>.Instance.GetAllMods().Where(m => m.activated))
            {
                var dir = Path.Combine(mod.dirInfo.FullName, "Assemblies");
                if (!Directory.Exists(dir)) continue;
                foreach (string dll in Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories))
                {
                    try {
                        var name = AssemblyName.GetAssemblyName(dll);
                        if (!paths.ContainsKey(name.FullName)) paths.Add(name.FullName, dll);
                        var loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.FullName == name.FullName);
                        if (loaded != null && loaded.GetReferencedAssemblies().Any(refName => refName.Name == "Assembly-CSharp"))
                            Append(env, "mod", "name", name.FullName);
                    } catch (BadImageFormatException) { }
                }
            }
            // Enabled feature DLLs are outside Assemblies. Use the active set from this
            // session, even when the user has already changed next launch's settings.
            foreach (var feature in BEPFTU.Base.Features.All.Where(f => f.Id != "Base" && BEPFTU.Base.Features.IsActive(f.Id)))
            {
                var file = Path.Combine(BEPFTU.Base.ModPaths.ModRoot, "Features", feature.Id, feature.Dll);
                var name = AssemblyName.GetAssemblyName(file).FullName;
                paths[name] = file;
                Append(env, "mod", "name", name, "feature", feature.Id);
            }
            foreach (var pair in paths) Append(env, "assembly", "name", pair.Key, "path", pair.Value);
            foreach (var lib in AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "0Harmony"))
            {
                Type harmony = lib.GetType("HarmonyLib.Harmony");
                if (harmony == null) continue;
                var get = harmony.GetMethod("GetPatchInfo", new[]{typeof(MethodBase)});
                foreach (MethodBase original in (IEnumerable)harmony.GetMethod("GetAllPatchedMethods").Invoke(null, null))
                {
                    if (!Relevant(original)) continue;
                    var info = get.Invoke(null, new object[]{original});
                    foreach (string kind in Kinds)
                    {
                        var collection = info.GetType().GetField(kind)?.GetValue(info) as IEnumerable;
                        if (collection == null) continue;
                        foreach (object patch in collection)
                        {
                            var type = patch.GetType();
                            try
                            {
                                var method = (MethodInfo)type.GetProperty("PatchMethod").GetValue(patch, null);
                                if (method?.DeclaringType?.Assembly == typeof(WorkerEnvironment).Assembly &&
                                    method.DeclaringType != typeof(Reception.DetachedBookLookup) &&
                                    method.DeclaringType != typeof(FormationComposition)) continue;
                                if (method?.DeclaringType == null) throw new NotSupportedException();
                                var entry = Append(env, "patch", "kind", kind, "owner", (string)type.GetField("owner").GetValue(patch),
                                    "priority", type.GetField("priority").GetValue(patch).ToString());
                                Describe(entry, "original", original);
                                Describe(entry, "callback", method);
                                foreach (string order in new[]{"before", "after"})
                                    foreach (string owner in (string[])type.GetField(order).GetValue(patch) ?? new string[0])
                                        Append(entry, order).InnerText = owner;
                            }
                            catch (Exception e) { Append(env, "warning").InnerText = original.Name + " の動的パッチを復元できません " + e.GetType().Name; }
                        }
                    }
                }
            }
            // Preserve actual registered script aliases, including overrides of vanilla names.
            foreach (var field in typeof(AssemblyManager).GetFields(Members))
            {
                var dictField = field.FieldType.GetField("_dict", Members);
                var dict = dictField?.GetValue(field.GetValue(Singleton<AssemblyManager>.Instance)) as Dictionary<string, Type>;
                if (dict == null) continue;
                foreach (var pair in dict.Where(p => p.Value.Assembly != typeof(BattleUnitModel).Assembly))
                    Append(env, "script", "dict", field.Name, "key", pair.Key, "type", pair.Value.AssemblyQualifiedName);
            }
            return env;
        }

        // Resolve Base only after installing the worker's assembly resolver.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void RegisterFeatures(XmlElement env)
        {
            BEPFTU.Base.Features.Loaded("Base");
            foreach (var item in env.Children("mod").Where(x => x.HasAttribute("feature")))
                BEPFTU.Base.Features.Loaded(item.GetAttribute("feature"));
        }

        private static bool Relevant(MethodBase method)
        {
            Type t = method?.DeclaringType;
            if (t == null) return false;
            string name = t.Assembly.GetName().Name;
            if (t.Assembly != typeof(BattleUnitModel).Assembly)
                return !name.StartsWith("Unity", StringComparison.Ordinal) && !name.StartsWith("System", StringComparison.Ordinal) &&
                    name != "mscorlib" && name != "0Harmony" && name != "BEPFTU.SimulationBattle" && !name.StartsWith("Mono", StringComparison.Ordinal);
            return true; // Include hand UI pointers, buttons and selection panels patched by mods.
        }

        private static void Describe(XmlElement parent, string name, MethodBase method)
        {
            Append(parent, name, "type", method.DeclaringType.AssemblyQualifiedName, "name", method.Name, "sig", method.ToString());
        }

        internal static void Load(XmlElement env, List<string> warnings)
        {
            var paths = env.Children("assembly").ToDictionary(e => e.GetAttribute("name"), e => e.GetAttribute("path"));
            AppDomain.CurrentDomain.AssemblyResolve += (s, a) =>
            {
                var found = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.FullName == a.Name);
                if (found != null) return found;
                string path;
                return paths.TryGetValue(a.Name, out path) && File.Exists(path) ? Assembly.LoadFrom(path) : null;
            };
            foreach (var name in env.Children("mod").Select(x => x.GetAttribute("name")).Distinct())
            {
                try { Assembly.Load(name); }
                catch (Exception error) { warnings.Add(name + " (" + error.GetBaseException().Message + ")"); }
            }
            RegisterFeatures(env);
            Singleton<AssemblyManager>.Instance.Initialize();
            foreach (var item in env.Children("script"))
            {
                var type = Type.GetType(item.GetAttribute("type"), false);
                if (type == null) { warnings.Add("ページ効果の型を復元できません " + item.GetAttribute("key")); continue; }
                var field = typeof(AssemblyManager).GetField(item.GetAttribute("dict"), Members);
                var table = field.GetValue(Singleton<AssemblyManager>.Instance);
                ((Dictionary<string, Type>)table.GetType().GetField("_dict", Members).GetValue(table))[item.GetAttribute("key")] = type;
            }
            warnings.AddRange(env.Children("warning").Select(e => e.InnerText));
            var library = Assembly.Load("0Harmony");
            Type harmony = library.GetType("HarmonyLib.Harmony", true);
            Type harmonyMethod = library.GetType("HarmonyLib.HarmonyMethod", true);
            var patchMethod = harmony.GetMethods().Where(m => m.Name == "Patch" && m.GetParameters().Length >= 5)
                .OrderByDescending(m => m.GetParameters().Length).First();
            var owners = new Dictionary<string,object>();
            foreach (var p in env.Children("patch"))
            {
                string id = p.GetAttribute("owner");
                try
                {
                    var original = Resolve(p["original"]);
                    var callback = (MethodInfo)Resolve(p["callback"]);
                    object owner;
                    if (!owners.TryGetValue(id, out owner)) owners.Add(id, owner = Activator.CreateInstance(harmony, id));
                    var descriptor = Activator.CreateInstance(harmonyMethod, callback);
                    harmonyMethod.GetField("priority").SetValue(descriptor, int.Parse(p.GetAttribute("priority")));
                    foreach (string order in new[]{"before","after"})
                        harmonyMethod.GetField(order).SetValue(descriptor, p.Children(order).Select(x => x.InnerText).ToArray());
                    var args = new object[patchMethod.GetParameters().Length];
                    args[0] = original;
                    args[Array.IndexOf(Kinds, p.GetAttribute("kind")) + 1] = descriptor;
                    patchMethod.Invoke(owner, args);
                }
                catch (Exception e) { warnings.Add(id + " / " + p["original"].GetAttribute("name") + " のパッチ未反映 (" + e.GetBaseException().GetType().Name + ")"); }
            }
        }

        private static MethodBase Resolve(XmlElement element)
        {
            var type = Type.GetType(element.GetAttribute("type"), true);
            return type.GetMethods(Members).Cast<MethodBase>().Concat(type.GetConstructors(Members))
                .Single(m => m.Name == element.GetAttribute("name") && m.ToString() == element.GetAttribute("sig"));
        }
    }
}
