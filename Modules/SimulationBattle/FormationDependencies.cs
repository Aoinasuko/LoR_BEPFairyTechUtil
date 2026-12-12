using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BEPFTU.Base;
using HarmonyLib;
using Mod;

namespace BEPFTU.SimulationBattle
{
    internal static class FormationDependencies
    {
        internal static readonly string[] Framework = { ModPaths.PackageId, "DeviceOfHermes" };

        // Only report explicitly used features as requirements for the integrated mod.
        internal static string FeatureFor(string source)
        {
            if (source?.StartsWith("BEPFTU.", StringComparison.Ordinal) != true) return null;
            return Features.All.FirstOrDefault(f => f.Dll == source + ".dll")?.Id;
        }

        internal static Dictionary<string, string> ActiveTitles()
        {
            var titles = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var mod in Singleton<ModContentManager>.Instance.GetAllMods().Where(m => m.activated))
            {
                var info = mod.invInfo?.workshopInfo;
                if (info == null || string.IsNullOrWhiteSpace(info.uniqueId)) continue;
                var title = string.IsNullOrWhiteSpace(info.title) ? info.uniqueId : info.title;
                titles[info.uniqueId] = string.Join(" ", title.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
            }
            foreach (var skin in Singleton<CustomizingResourceLoader>.Instance.GetWorkshopSkinDataAll())
            {
                var id = skin?.contentFolderIdx;
                if (string.IsNullOrWhiteSpace(id) || titles.ContainsKey(id)) continue;
                titles[id] = string.IsNullOrWhiteSpace(skin.dataName) ? id : skin.dataName.Replace('\r', ' ').Replace('\n', ' ').Trim();
            }
            return titles;
        }

        private static Dictionary<string, List<Assembly>> Assemblies =>
            AccessTools.Field(typeof(AssemblyManager), "_assemblyDict")?.GetValue(Singleton<AssemblyManager>.Instance)
                as Dictionary<string, List<Assembly>>;

        // Include dependencies on other active mod assemblies even when the provider supplies
        // no book or card of its own. Native/framework assemblies have no package owner.
        internal static void Expand(HashSet<string> ids, Dictionary<string, string> active, ISet<string> features)
        {
            var packages = Assemblies;
            if (packages == null) return;
            var owners = packages.Where(p => active.ContainsKey(p.Key))
                .SelectMany(p => p.Value.Select(a => new { Name = a.GetName().Name, Id = p.Key }))
                .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Select(p => p.Id).Distinct().ToArray(), StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<string>(ids);
            string managed = Path.Combine(UnityEngine.Application.dataPath, "Managed");
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                if (!packages.TryGetValue(id, out var list)) continue;
                foreach (var assembly in list)
                    foreach (var referenced in assembly.GetReferencedAssemblies())
                    {
                        if (!owners.TryGetValue(referenced.Name, out var choices) || choices.Length != 1) continue;
                        if (File.Exists(Path.Combine(managed, referenced.Name + ".dll"))) continue;
                        if (choices[0] == ModPaths.PackageId && id != ModPaths.PackageId)
                        {
                            var feature = Features.All.FirstOrDefault(f => f.Dll == referenced.Name + ".dll");
                            if (feature != null && !feature.Required) features.Add(feature.Id);
                        }
                        if (ids.Add(choices[0])) queue.Enqueue(choices[0]);
                    }
            }
        }

        private static void TrackScript(string dictionary, string script, Action<string> require)
        {
            if (string.IsNullOrEmpty(script)) return;
            var manager = Singleton<AssemblyManager>.Instance;
            var table = AccessTools.Field(typeof(AssemblyManager), dictionary)?.GetValue(manager);
            if (table == null) return;
            var entries = AccessTools.Field(table.GetType(), "_dict")?.GetValue(table) as Dictionary<string, Type>;
            if (entries == null || !entries.TryGetValue(script, out var type) || type.Assembly == typeof(AssemblyManager).Assembly) return;
            TrackAssembly(type.Assembly, require);
        }

        private static void TrackAssembly(Assembly assembly, Action<string> require)
        {
            string source = assembly.GetName().Name;
            if (FeatureFor(source) != null) { require(source); return; }
            var packages = Assemblies;
            if (packages != null)
                foreach (var pair in packages)
                    if (pair.Value.Contains(assembly)) { require(pair.Key); break; }
        }

        internal static void TrackPassive(PassiveXmlInfo info, Action<string> require)
        {
            if (info == null) return;
            if (info.workshopID?.StartsWith("@bep.pageappend.lore.", StringComparison.Ordinal) == true)
                require("BEPFTU.PageAppend");
            else if (LorId.IsModId(info.workshopID)) require(info.workshopID);
            TrackScript("_passiveAbilityDict", string.IsNullOrEmpty(info.script) ? info.id.id.ToString() : info.script, require);
        }

        internal static void TrackAbnormality(EmotionCardXmlInfo info, Action<string> require)
        {
            if (info?.Script == null) return;
            var factory = AccessTools.TypeByName("DeviceOfHermes.EmotionAbilityFactory");
            var registered = factory == null ? null : AccessTools.Field(factory, "abilities")?.GetValue(null) as Dictionary<string, Type>;
            foreach (var script in info.Script)
            {
                if (string.IsNullOrWhiteSpace(script)) continue;
                string name = "EmotionCardAbility_" + script.Trim();
                if (typeof(EmotionCardAbilityBase).Assembly.GetType(name, false) != null) continue;
                if (registered != null && registered.TryGetValue(script, out var custom))
                {
                    require("DeviceOfHermes");
                    TrackAssembly(custom.Assembly, require);
                }
            }
        }

        internal static void TrackPage(LorId id, Action<string> require)
        {
            var keywords = OpponentHandActions.Keywords;
            var visited = new HashSet<LorId>();
            var pending = new Queue<LorId>();
            if (id != null) pending.Enqueue(id);
            while (pending.Count > 0)
            {
                var page = pending.Dequeue();
                if (!visited.Add(page)) continue;
                if (LorId.IsModId(page.packageId)) require(page.packageId);
                var info = ItemXmlDataList.instance.GetCardItem(page, true);
                if (info != null)
                {
                    TrackScript("_diceCardSelfAbilityDict", info.Script, require);
                    TrackScript("_diceCardPriorityDict", info.PriorityScript, require);
                    foreach (var die in info.DiceBehaviourList)
                    {
                        TrackScript("_diceCardAbilityDict", die.Script, require);
                        TrackScript("_behaviourActionDict", die.ActionScript, require);
                    }
                }
                if (keywords == null) continue;
                // Keyword-bearing cards may declare their abilities entirely in XML, without any assembly reference.
                bool used = Keyword(keywords, "HasIncineration", page) | Keyword(keywords, "IsBanned", page);
                used |= Keyword(keywords, "TryGetRecollectionWait", page, 0) || Keyword(keywords, "TryGetBasePower", page, 0)
                    || (int)AccessTools.DeclaredMethod(keywords, "GetGroupCombatCount").Invoke(null, new object[] { page }) > 0;
                foreach (var name in new[] { "TryGetChoiceTarget", "TryGetEvolution" })
                {
                    var args = name == "TryGetChoiceTarget" ? new object[] { page, null } : new object[] { page, 0, null };
                    if (!Keyword(keywords, name, args)) continue;
                    used = true;
                    if (args[args.Length - 1] is LorId target) pending.Enqueue(target);
                }
                if (used)
                {
                    require("BEPFTU.ExtraKeyword");
                    require("DeviceOfHermes");
                }
            }
        }

        private static bool Keyword(Type keywords, string method, params object[] args) =>
            AccessTools.DeclaredMethod(keywords, method)?.Invoke(null, args) is bool value && value;
    }
}
