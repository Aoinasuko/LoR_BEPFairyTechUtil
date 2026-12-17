using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

internal static class Program
{
    internal static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length != 3) throw new ArgumentException("Expected package directory, game Managed directory and Hermes mod directory.");
            string package = Path.GetFullPath(args[0]);
            var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var folder in new[] { args[1], Path.Combine(args[2], "Assemblies"), package })
            {
                foreach (var file in Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories))
                {
                    // The worker runs out of process and must not shadow Hermes dependencies.
                    if (file.StartsWith(Path.Combine(package, "Features", "SimulationBattle", "Worker") + Path.DirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase)) continue;
                    paths[Path.GetFileNameWithoutExtension(file)] = file;
                }
            }
            AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
                paths.TryGetValue(new AssemblyName(e.Name).Name, out var file) ? Assembly.LoadFrom(file) : null;
            Run(package, paths);
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error.GetBaseException()); return 1; }
    }

    // Install the resolver before the JIT requests the distributed Base assembly.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(string package, Dictionary<string, string> paths)
    {
        Require(string.Equals(BEPFTU.Base.ModPaths.ModRoot, package, StringComparison.OrdinalIgnoreCase),
            "Test resolved Base outside the selected distribution.");
        FeatureChecks.Run(package);
        DistributionChecks.Run(package, paths);
        RecordChecks.Run(package);
        AnimationChecks.Run();
        StoryChecks.Run(package);
        SparringChecks.Run(package);
        // Install exploration's script patches before the first native die queue is built.
        ExplorationChecks.Run(package);
        ExtraDiceChecks.Run();
        ExtraKeywordXmlChecks.Run();
        SubTargetChecks.Run();
        BattlePageDescSizeChecks.Run();
        ReceptionListChecks.Run();
        SwapLibrarianChecks.Run();
        FavoriteFolderChecks.Run();
        SymbolCatalogChecks.Run(package);
        SymbolStatsChecks.Run();
        SymbolAttributionChecks.Run();
        SymbolSaveChecks.Run();
        SymbolRewardChecks.Run();
        ShopSymbolChecks.Run();
        ShopPurchaseChecks.Run();
        PageSalePriceChecks.Run();
        ReceptionPointChecks.Run();
        RaidFormationSaveChecks.Run();
        CoreFusionProtectionChecks.Run();
        PageProtectionChecks.Run();
    }
}
