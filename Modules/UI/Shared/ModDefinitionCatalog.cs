using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using BEPFTU.Base;
using Mod;

namespace BEPKeywordSet
{
    // Load the feature's own definitions first. A page can then reference any
    // active mod's definitions, regardless of the order its pages are read in.
    internal sealed class ModDefinitionCatalog<TDefinition, TEffect> where TDefinition : class where TEffect : class
    {
        private readonly Dictionary<string, TDefinition> definitions = new Dictionary<string, TDefinition>(StringComparer.Ordinal);
        private readonly string folder, root, child, prefix;
        private readonly Action<string> warn;
        private readonly Func<string, XmlElement, TEffect, TDefinition> create;
        private ILookup<string, Type> scripts;

        internal ModDefinitionCatalog(string folder, string root, string child, string prefix,
            Action<string> warn, Func<string, XmlElement, TEffect, TDefinition> create)
        {
            this.folder = folder;
            this.root = root;
            this.child = child;
            this.prefix = prefix;
            this.warn = warn;
            this.create = create;
        }

        internal TDefinition Find(string id) => id != null && definitions.TryGetValue(id, out var value) ? value : null;

        internal void LoadActiveMods()
        {
            foreach (var mod in Singleton<ModContentManager>.Instance.GetAllMods()
                .Where(m => m.activated && m.dirInfo != null && m.invInfo?.workshopInfo?.uniqueId != ModPaths.PackageId)
                .OrderBy(m => m.invInfo?.workshopInfo?.uniqueId, StringComparer.Ordinal))
                Load(mod.dirInfo.FullName);
        }

        internal void Load(string directory)
        {
            string path = Path.Combine(directory, folder, root + ".xml");
            if (!File.Exists(path)) return;
            try
            {
                var document = Features.ReadXml(path);
                if (document?.Name != root) throw new FormatException("Expected <" + root + ">.");
                foreach (XmlElement node in document.SelectNodes(child))
                {
                    string id = node.GetAttribute("Id").Trim();
                    try
                    {
                        if (id.Length == 0 || definitions.ContainsKey(id)) throw new FormatException("Missing or duplicate Id.");
                        var effect = Resolve(node.GetAttribute("Effect").Trim(), directory);
                        definitions.Add(id, create(id, node, effect));
                    }
                    catch (Exception error)
                    {
                        warn(path + " / " + id + ": " + error.GetBaseException().Message);
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is XmlException || error is FormatException)
            {
                warn(path + ": " + error.Message);
            }
        }

        private TEffect Resolve(string suffix, string directory)
        {
            if (suffix.Length == 0) return null;
            string name = prefix + suffix;
            var own = typeof(TEffect).Assembly;
            Type script = own.GetType(typeof(TEffect).Namespace + "." + name);
            if (script == null)
            {
                if (scripts == null)
                    scripts = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic && a != own)
                        .SelectMany(ExportedScripts).Where(IsScript).ToLookup(t => t.Name, StringComparer.Ordinal);
                var matches = scripts[name].ToArray();
                if (matches.Length > 1)
                {
                    var local = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    matches = matches.Where(t => t.Assembly.Location.StartsWith(local, StringComparison.OrdinalIgnoreCase)).ToArray();
                }
                if (matches.Length == 1) script = matches[0];
            }
            if (!IsScript(script)) throw new FormatException("Expected a unique public " + name + " with a parameterless constructor.");
            return (TEffect)Activator.CreateInstance(script);
        }

        private bool IsScript(Type type) => type != null && type.IsVisible && !type.IsAbstract &&
            !type.ContainsGenericParameters && type.Name.StartsWith(prefix, StringComparison.Ordinal) &&
            type.IsSubclassOf(typeof(TEffect)) && type.GetConstructor(Type.EmptyTypes) != null;

        private static IEnumerable<Type> ExportedScripts(Assembly assembly)
        {
            try { return assembly.GetExportedTypes(); }
            catch (ReflectionTypeLoadException error) { return error.Types; }
            catch (Exception error) when (error is TypeLoadException || error is IOException || error is NotSupportedException)
            { return Type.EmptyTypes; }
        }
    }
}
