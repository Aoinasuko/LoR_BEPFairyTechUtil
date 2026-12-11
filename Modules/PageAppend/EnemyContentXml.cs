using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using Mod;
using UnityEngine;

namespace BEPPageAppend
{
    internal static class EnemyContentXml
    {
        private static bool loaded;

        internal static void EnsureLoaded()
        {
            if (loaded || ItemXmlDataList.instance.GetCardList() == null) return;
            var mods = Singleton<ModContentManager>.Instance.GetAllMods();
            if (mods == null) return;
            var active = mods.Where(mod => mod.activated).ToList();
            var enabled = new HashSet<string>(active.Select(mod => mod.invInfo.workshopInfo.uniqueId), StringComparer.Ordinal);
            if (!enabled.Contains(BEPFTU.Base.ModPaths.PackageId)) return;
            loaded = true;
            foreach (var host in active)
            {
                string pid = host.invInfo.workshopInfo.uniqueId;
                ReadFile(host.dirInfo.FullName, "Pages.xml", "PageAppend", "Page", node => EnemyPageCatalog.Register(node, pid, enabled));
                ReadFile(host.dirInfo.FullName, "EnemyAttributions.xml", "EnemyAttributions", "Enemy",
                    node => EnemyAttributionCatalog.Register(node, pid, enabled));
            }
        }

        private static void ReadFile(string modDirectory, string filename, string rootName, string rowName, Action<XmlElement> register)
        {
            string path = Path.Combine(modDirectory, "BEPFTU.PageAppend", filename);
            if (!File.Exists(path)) return;
            try
            {
                var xml = new XmlDocument { XmlResolver = null };
                using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                    xml.Load(reader);
                var root = xml.DocumentElement;
                if (root == null || root.Name != rootName || root.GetAttribute("version") != "1")
                    throw new InvalidDataException("Expected <" + rootName + " version=\"1\">.");
                foreach (var node in root.ChildNodes.OfType<XmlElement>())
                {
                    try
                    {
                        if (node.Name != rowName) throw new InvalidDataException("Expected <" + rowName + ">.");
                        register(node);
                    }
                    catch (Exception error)
                    {
                        Debug.LogWarning("[PageAppend] " + path + ", " + rowName + " " + node.GetAttribute("id") + ": " + error.Message);
                    }
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("[PageAppend] " + path + ": " + error.Message);
            }
        }

        internal static XmlElement Child(XmlElement parent, string name)
        {
            var nodes = parent.ChildNodes.OfType<XmlElement>().Where(child => child.Name == name).Take(2).ToList();
            if (nodes.Count > 1) throw new InvalidDataException("Duplicate <" + name + ">.");
            return nodes.FirstOrDefault();
        }

        internal static bool RequirementsMet(XmlElement parent, HashSet<string> enabled)
        {
            var requires = Child(parent, "Requires");
            if (requires == null) return true;
            foreach (var mod in requires.ChildNodes.OfType<XmlElement>())
            {
                if (mod.Name != "Mod" || string.IsNullOrWhiteSpace(mod.InnerText))
                    throw new InvalidDataException("Expected <Mod>package.id</Mod> in <Requires>.");
                if (!enabled.Contains(mod.InnerText.Trim())) return false;
            }
            return true;
        }

        internal static LorId ReadId(XmlElement node, string value, string defaultPid, HashSet<string> enabled)
        {
            if (!int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                throw new InvalidDataException("Invalid ID in <" + node.Name + ">.");
            var id = LorId.MakeLorId(new LorIdXml(node.GetAttribute("Pid").Trim(), number), defaultPid);
            if (id.IsWorkshop() && !enabled.Contains(id.packageId))
                throw new InvalidDataException("Unavailable package for <" + node.Name + ">: " + id.packageId);
            return id;
        }

        internal static void Invalidate()
        {
            EnemyPageCatalog.Clear();
            EnemyAttributionCatalog.Clear();
            loaded = false;
        }

        [HarmonyPatch(typeof(LibraryModel), nameof(LibraryModel.Init))]
        private static class LoadForLibrary
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix() => EnsureLoaded();
        }

        [HarmonyPatch(typeof(ModContentManager), nameof(ModContentManager.SetActiveContents))]
        private static class ChangeModSelection
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix() => Invalidate();

            // A mod can perform an early lookup while Ruina is still loading its dependencies.
            [HarmonyPriority(Priority.Last)]
            private static void Postfix() => Invalidate();
        }

        [HarmonyPatch]
        private static class ReplaceNativeCatalog
        {
            private static IEnumerable<MethodBase> TargetMethods() => new MethodBase[]
            {
                AccessTools.Method(typeof(ItemXmlDataList), nameof(ItemXmlDataList.InitCardInfo)),
                AccessTools.Method(typeof(PassiveXmlList), nameof(PassiveXmlList.Init)),
                AccessTools.Method(typeof(BookXmlList), nameof(BookXmlList.Init)),
                AccessTools.Method(typeof(EnemyUnitClassInfoList), nameof(EnemyUnitClassInfoList.Init))
            };

            [HarmonyPriority(Priority.Last)]
            private static void Postfix() => Invalidate();
        }
    }
}
