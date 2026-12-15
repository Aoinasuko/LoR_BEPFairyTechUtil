using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DeviceOfHermes.Boot;
using DeviceOfHermes.Resource;
using Mod;
using UnityEngine;

namespace BEPFTU.Base
{
    // Hermes invokes this before Ruina scans the other selected mods' ability types.
    public sealed class Bootstrap : HermesInitializer
    {
        public void OnInitMod()
        {
            if (Features.IsActive("Base")) return;
            try
            {
                Features.Initialize(Path.Combine(ModPaths.ModRoot, "BEPFTU.Base", "Features.xml"), Path.Combine(ModPaths.SaveFolder("Base"), "Features.xml"));
                var manager = Singleton<AssemblyManager>.Instance;
                var register = typeof(AssemblyManager).GetMethod("LoadTypesFromAssembly", BindingFlags.Instance | BindingFlags.NonPublic);
                var table = (Dictionary<string, List<Assembly>>)typeof(AssemblyManager)
                    .GetField("_assemblyDict", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
                var list = new List<Assembly>();
                table[ModPaths.PackageId] = list;
                list.Add(typeof(Bootstrap).Assembly);
                var assemblies = new Dictionary<string, Assembly>();
                Features.Loaded("Base");
                PageProtection.Install();
                var loadOrder = Features.ForLoading(SelectedModIds()).ToList();
                // Materialize only enabled files before registration, so peer types resolve regardless of XML display order.
                foreach (var f in loadOrder)
                {
                    try
                    {
                        string file = Path.Combine(ModPaths.ModRoot, "Features", f.Id, f.Dll);
                        if (AssemblyName.GetAssemblyName(file).Name != Path.GetFileNameWithoutExtension(f.Dll))
                            throw new InvalidDataException("Assembly name does not match " + f.Dll);
                        assemblies.Add(f.Id, Assembly.LoadFrom(file));
                    }
                    catch (Exception e) { Report(f.Id, e); }
                }
                foreach (var f in loadOrder.Where(f => assemblies.ContainsKey(f.Id)))
                {
                    try
                    {
                        if (!f.Dependencies.All(Features.IsActive)) throw new InvalidOperationException("A required feature failed to load.");
                        switch (f.Id)
                        {
                            case "PageAppend": ModPaths.Migrate(f.Id, "PageAppend"); break;
                            case "Raid": ModPaths.Migrate(f.Id, "BEPRaidBattle"); break;
                            case "Shop": ModPaths.Migrate(f.Id, "BEPLibraryShop"); break;
                            case "BattleFormation": ModPaths.SaveFolder(f.Id); break;
                        }
                        var assembly = assemblies[f.Id];
                        register.Invoke(manager, new object[] { assembly });
                        list.Add(assembly);
                        Features.Loaded(f.Id);
                    }
                    catch (Exception e) { Report(f.Id, e); }
                }
                TextModel.OnLoadLocalize += LoadText;
                if (Features.IsActive("Shop") || Features.IsActive("PageAppend"))
                    DetachedBookPreview.Install();
                Debug.Log("[BEPFTU] Registered: " + string.Join(", ", Features.Active));
            }
            catch (Exception e) { Report("Base", e); }
        }

        private static IEnumerable<string> SelectedModIds()
        {
            // SetActiveContents clears ModContentInfo.activated and then loads mods one by one.
            // When Hermes runs first, only its preloader has the complete current selection.
            var preloader = typeof(HermesInitializer).Assembly.GetType("DeviceOfHermes.Boot.HermesPreloader");
            var field = preloader?.GetField("ActiveMods", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (!(field?.GetValue(null) is IEnumerable<ModContentInfo> mods))
            {
                Debug.LogWarning("[BEPFTU] Hermes mod selection unavailable. Skipping mod-dependent features.");
                yield break;
            }
            foreach (var mod in mods)
            {
                var id = mod?.invInfo?.workshopInfo?.uniqueId;
                if (!string.IsNullOrEmpty(id)) yield return id;
            }
        }

        private static void Report(string id, Exception error)
        {
            var msg = "[BEPFTU." + id + "] " + error.GetBaseException();
            Debug.LogError(msg);
            Singleton<ModContentManager>.Instance.AddErrorLog(msg);
        }

        private static void LoadText(string language)
        {
            foreach (var lang in new[] { "en", language }.Where(l => !string.IsNullOrEmpty(l)).Distinct())
            {
                var folder = Path.Combine(ModPaths.ModRoot, "LocalizeBase", ModPaths.FileName(lang), "etc");
                if (!Directory.Exists(folder)) continue;
                foreach (var file in Directory.GetFiles(folder, "*.xml"))
                {
                    try
                    {
                        foreach (System.Xml.XmlElement item in Features.ReadXml(file).SelectNodes("text"))
                            TextModel.SetTextData(item.GetAttribute("id"), item.InnerText, true);
                    }
                    catch (Exception e) { Debug.LogWarning("[BEPFTU] " + file + ": " + e.Message); }
                }
            }
        }
    }
}
