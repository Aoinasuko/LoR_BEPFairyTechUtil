using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace BEPKeywordSet
{
    internal sealed class ExtendedHand_ScriptTypes
    {
        private ILookup<string, Type> types;

        internal Type Resolve(string suffix, string directory)
        {
            if (types == null)
                types = AppDomain.CurrentDomain.GetAssemblies().Where(assembly => !assembly.IsDynamic)
                    .SelectMany(ExportedTypes)
                    .Where(type => type != null && type.Name.StartsWith("BEPExtraHand_", StringComparison.Ordinal) &&
                        type.IsSubclassOf(typeof(BEPExtraHand_Base)) && !type.IsAbstract && !type.ContainsGenericParameters &&
                        type.GetConstructor(Type.EmptyTypes) != null)
                    .ToLookup(type => type.Name, StringComparer.Ordinal);
            var matches = types["BEPExtraHand_" + suffix].ToList();
            if (matches.Count <= 1) return matches.FirstOrDefault();
            var packageRoot = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var local = matches.Where(type => type.Assembly.Location.StartsWith(packageRoot, StringComparison.OrdinalIgnoreCase)).ToList();
            return local.Count == 1 ? local[0] : null;
        }

        private static IEnumerable<Type> ExportedTypes(Assembly assembly)
        {
            try { return assembly.GetExportedTypes(); }
            catch (ReflectionTypeLoadException error) { return error.Types.Where(type => type?.IsVisible == true); }
            catch (Exception error) when (error is TypeLoadException || error is IOException || error is NotSupportedException)
            { return Type.EmptyTypes; }
        }
    }
}
