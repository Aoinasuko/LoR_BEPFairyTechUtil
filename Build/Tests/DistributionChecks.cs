using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Xml;
using BEPFTU.Base;

internal static class DistributionChecks
{
    internal static void Run(string root, Dictionary<string, string> paths)
    {
        var features = Features.All.ToDictionary(f => f.Id);
        var manifest = Read(Path.Combine(root, "BEPFTU.Base", "Features.xml"));
        var dependencies = manifest.SelectNodes("/Features/Feature").Cast<XmlElement>().ToDictionary(
            node => node.GetAttribute("id"),
            node => node.GetAttribute("requires").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries));
        var workshop = Read(Path.Combine(root, "StageModInfo.xml")).SelectSingleNode("/NormalInvitation/Workshop");
        Program.Require(workshop["ID"].InnerText == ModPaths.PackageId && workshop["Title"].InnerText == "B.E.P Fairy Tech Util",
            "Unexpected Workshop identity.");
        CheckAsset(root, workshop["PreviewImage"].InnerText);
        CheckAsset(root, "ArtWork/FeatureSettings.png");
        var expectedDlls = new HashSet<string>(FeatureChecks.Expected.Select(id => "BEPFTU." + id + ".dll"), StringComparer.OrdinalIgnoreCase);
        const string worker = "Features/SimulationBattle/Worker/";
        foreach (var path in new[] { worker + "PrepareWorker.exe", worker + "Cecil-LICENSE.txt", worker + "Mono.Cecil.dll",
            "BEPFTU.ExtraMenu/SimulationBattle/Buttons.xml", "BEPFTU.ExtraManual/SimulationBattle/Manual.xml",
            "BEPFTU.ExtraManual/SubTargetSelect/Manual.xml",
            "BEPFTU.ExtraManual/SwapLibrarian/Manual.xml",
            "BEPFTU.ExtraManual/FavoriteFolder/Manual.xml",
            "BEPFTU.ExtraManual/CustomBattleSymbol/Manual.xml",
            "BEPFTU.ExtraMenu/BattlePageDescSize/Buttons.xml",
            "BEPFTU.ExtraDice/ExtraDice.xml",
            "BEPFTU.ExtraKeyword/ExtraKeywords.xml",
            "BEPFTU.ExtraMenu/PageExplorationBattle/Buttons.xml", "BEPFTU.ExtraManual/PageExplorationBattle/Manual.xml",
            "BEPFTU.ExtraMenu/DevAnimationEditer/Buttons.xml", "BEPFTU.ExtraManual/DevAnimationEditer/Manual.xml",
            "Features/Record/RecordEncoder.exe", "BEPFTU.ExtraMenu/Record/Buttons.xml", "BEPFTU.ExtraManual/Record/Manual.xml",
            "BEPFTU.PageExplorationBattle/README.ja.md" })
            CheckAsset(root, path);
        var workerCecil = Path.GetFullPath(Path.Combine(root, worker, "Mono.Cecil.dll"));
        var files = Directory.GetFiles(root, "*.dll", SearchOption.AllDirectories);
        var shippedDlls = files.Where(path => !path.Equals(workerCecil, StringComparison.OrdinalIgnoreCase)).Select(Path.GetFileName).ToArray();
        Program.Require(shippedDlls.Length == expectedDlls.Count && expectedDlls.SetEquals(shippedDlls),
            "The package must contain exactly the expected feature DLLs. Found: " + string.Join(", ", shippedDlls));
        if (File.Exists(root + ".zip"))
        {
            string parent = Directory.GetParent(root).FullName + Path.DirectorySeparatorChar;
            var expectedEntries = new HashSet<string>(Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                .Select(f => f.Substring(parent.Length).Replace('\\', '/')), StringComparer.Ordinal);
            using (var archive = ZipFile.OpenRead(root + ".zip"))
            {
                var entries = archive.Entries.Where(e => e.Name.Length != 0).ToList();
                Program.Require(entries.Count == expectedEntries.Count && expectedEntries.SetEquals(entries.Select(e => e.FullName.Replace('\\', '/'))),
                    "The release ZIP must contain the same files in the same directories as the package.");
            }
        }
        var assemblies = new Dictionary<string, Assembly>();
        foreach (var feature in features.Values)
        {
            string path = feature.Id == "Base"
                ? Path.Combine(root, "Assemblies", "HermesAssemblies", feature.Dll)
                : Path.Combine(root, "Features", feature.Id, feature.Dll);
            var copies = Directory.GetFiles(root, feature.Dll, SearchOption.AllDirectories);
            Program.Require(copies.Length == 1 && copies[0].Equals(path, StringComparison.OrdinalIgnoreCase), "Incorrect DLL placement: " + feature.Id);
            var assembly = Assembly.LoadFrom(path);
            string name = "BEPFTU." + feature.Id;
            Program.Require(assembly.GetName().Name == name, "Mismatched assembly name for " + feature.Id);
            assemblies.Add(name, assembly);
            var allowed = new HashSet<string>(features.Values.Where(f => f.Required).Select(f => f.Id));
            AddDependencies(feature.Id, dependencies, allowed);
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                CheckReference(reference, paths, name);
                if (reference.Name.StartsWith("BEPFTU.", StringComparison.Ordinal))
                    Program.Require(allowed.Contains(reference.Name.Substring("BEPFTU.".Length)),
                        name + " directly loads an optional DLL outside its manifest dependencies: " + reference.Name);
            }
            // This is also the operation Ruina uses to enumerate scripts in a selected DLL.
            var types = assembly.GetTypes();
            Program.Require(feature.Id == "Base"
                    ? types.Any(t => t.GetInterfaces().Any(i => i.FullName == "DeviceOfHermes.Boot.HermesInitializer"))
                    : types.Any(t => typeof(ModInitializer).IsAssignableFrom(t)),
                "Missing module initializer for " + feature.Id);
        }
        Console.WriteLine("PASS {0} module DLLs, their initializers, optional DLL placement and references against deployed game and Hermes libraries.", shippedDlls.Length);
        int buttons = 0, images = 0, manuals = 0;
        foreach (var feature in features.Values)
        {
            string file = Path.Combine(root, "BEPFTU.ExtraMenu", feature.Id, "Buttons.xml");
            if (File.Exists(file))
            {
                var document = Read(file);
                Program.Require(document.DocumentElement.Name == "ExMenu" && document.DocumentElement.GetAttribute("version") == "1", "Invalid " + file);
                foreach (XmlElement button in document.SelectNodes("/ExMenu/Button"))
                {
                    var action = button["Action"];
                    string owner = "BEPFTU." + feature.Id;
                    Program.Require(action.GetAttribute("assembly") == owner, "Incorrect XML action owner in " + file);
                    var type = assemblies[owner].GetType(action.GetAttribute("type"), true);
                    CheckMethod(type, action.GetAttribute("method"), typeof(void));
                    if (action.HasAttribute("visibleWhen")) CheckMethod(type, action.GetAttribute("visibleWhen"), typeof(bool));
                    if (button["Icon"] != null) CheckAsset(root, button["Icon"].InnerText);
                    buttons++;
                }
            }
            file = Path.Combine(root, "BEPFTU.ExtraManual", feature.Id, "Manual.xml");
            if (!File.Exists(file)) continue;
            manuals++;
            var manual = Read(file);
            Program.Require(manual.SelectNodes("/Manual[@version='1']/Category/Entry/Page/Text").Count > 0, "Empty manual in " + file);
            foreach (XmlElement image in manual.SelectNodes("/Manual/Category/Entry/Page/Image"))
            {
                var translations = image.ChildNodes.OfType<XmlElement>().ToList();
                foreach (var value in translations.Count == 0 ? new[] { image } : translations.ToArray())
                {
                    CheckAsset(root, value.InnerText);
                    images++;
                }
            }
        }
        Program.Require(buttons >= 5 && manuals >= 4 && images > 0, "Missing built-in menu or manual registrations.");
        Console.WriteLine("PASS {0} menu action bindings, {1} manuals, {2} manual image references and settings icon.", buttons, manuals, images);
    }

    private static void AddDependencies(string id, Dictionary<string, string[]> graph, HashSet<string> allowed)
    {
        foreach (var target in graph[id])
            if (allowed.Add(target)) AddDependencies(target, graph, allowed);
    }

    private static void CheckReference(AssemblyName reference, Dictionary<string, string> paths, string owner)
    {
        Program.Require(paths.TryGetValue(reference.Name, out var path) && AssemblyName.GetAssemblyName(path).Name == reference.Name,
            owner + " requires " + reference.Name + " which is unavailable in the selected distribution, game or Hermes.");
    }

    private static void CheckMethod(Type type, string name, Type returns)
    {
        var method = type.GetMethod(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
        Program.Require(type.IsVisible && method != null && !method.ContainsGenericParameters && method.ReturnType == returns,
            "Invalid menu action " + type.FullName + "." + name);
    }

    private static void CheckAsset(string root, string relative)
    {
        string path = Path.GetFullPath(Path.Combine(root, relative.Trim()));
        Program.Require(!Path.IsPathRooted(relative) && path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(path) && new FileInfo(path).Length != 0, "Missing or invalid asset: " + relative);
    }

    private static XmlDocument Read(string file)
    {
        var document = new XmlDocument { XmlResolver = null };
        using (var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            document.Load(reader);
        return document;
    }
}
