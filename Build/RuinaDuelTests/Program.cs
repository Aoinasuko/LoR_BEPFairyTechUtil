using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace BEPFTU.RuinaDuelPatch
{
    internal static class Program
    {
        private static readonly string[] Features = { "Base", "PageAppend", "Shop", "ExtraDice", "ExtraKeyword",
            "ExtraHand", "PageExplorationBattle", "SubTargetSelect" };

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length < 4) throw new ArgumentException("Expected package, game Managed, Hermes and RuinaDuel assembly folders.");
                var package = Path.GetFullPath(args[0]);
                var dirs = new[] { args[1], args[2], Path.Combine(args[2], "HermesAssemblies"), args[3],
                    Path.Combine(package, "Assemblies", "HermesAssemblies") }
                    .Concat(Directory.GetDirectories(Path.Combine(package, "Features"))).ToArray();
                AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
                {
                    string dll = new AssemblyName(e.Name).Name + ".dll";
                    foreach (var dir in dirs)
                    {
                        string path = Path.Combine(dir, dll);
                        if (File.Exists(path)) return Assembly.LoadFrom(path);
                    }
                    return null;
                };
                Assembly.LoadFrom(Path.Combine(args[3], "RuinaDuel.dll"));
                foreach (string feature in Features) Assembly.Load("BEPFTU." + feature);
                Run(package, args.ElementAtOrDefault(4));
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.GetBaseException());
                return 1;
            }
        }

        // Resolve dependencies before the JIT requests Base or any game classes.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Run(string package, string test)
        {
            if (!string.Equals(Base.ModPaths.ModRoot, package, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Tests did not load Base from the selected distribution.");
            Base.Features.Initialize(Path.Combine(package, "BEPFTU.Base", "Features.xml"), null);
            var automatic = Base.Features.ForLoading(new[] { Base.ModPaths.PackageId, "RuinaDuel" })
                .Single(f => f.Id == "RuinaDuelPatch");
            if (Base.Features.Visible.Contains(automatic) ||
                Base.Features.ForLoading(new[] { Base.ModPaths.PackageId }).Contains(automatic))
                throw new InvalidDataException("Duel compatibility should load automatically only with RuinaDuel.");
            var dll = Path.Combine(package, "Features", automatic.Id, automatic.Dll);
            var module = Assembly.ReflectionOnlyLoadFrom(dll);
            if (module.GetName().Name != typeof(Entry).Assembly.GetName().Name ||
                module.GetReferencedAssemblies().Any(a => a.Name == "RuinaDuel"))
                throw new InvalidDataException("Unexpected identity or hard dependency in " + automatic.Dll);
            foreach (var feature in Features) Base.Features.Loaded(feature);
            Base.Features.Loaded(automatic.Id);
            var suites = typeof(Program).Assembly.GetTypes().Where(t => t.Name.EndsWith("Tests") &&
                (string.IsNullOrEmpty(test) || t.Name == test)).OrderBy(t => t.Name).ToList();
            if (suites.Count == 0) throw new ArgumentException("No such test suite: " + test);
            foreach (var suite in suites)
            {
                suite.GetMethod("Run", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                Console.WriteLine("PASS " + suite.Name);
            }
        }
    }
}
