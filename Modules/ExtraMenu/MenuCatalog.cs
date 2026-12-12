using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using BEPFTU.Base;
using Mod;
using UnityEngine;

namespace BEPExMenu
{
    internal sealed class MenuButton
    {
        private readonly XmlElement label;
        private readonly Action open;
        private readonly Func<bool> visible;
        private readonly string source;
        internal bool OpensSettings { get; }
        internal Sprite Icon { get; }
        internal string Label => OpensSettings ? ExText.Get("FeatureSettings") : ExText.Label(label);

        internal MenuButton(Sprite icon) { Icon = icon; OpensSettings = true; }

        internal MenuButton(XmlElement label, Sprite icon, Action open, Func<bool> visible, string source)
        {
            this.label = label;
            Icon = icon;
            this.open = open;
            this.visible = visible;
            this.source = source;
        }

        internal bool IsVisible()
        {
            if (ExplorationServices.Active && !OpensSettings && open.Method.DeclaringType.Assembly.GetName().Name != "BEPFTU.PageExplorationBattle")
                return false;
            try { return visible == null || visible(); }
            catch (Exception e)
            {
                Debug.LogError("[B.E.P Ex Menu] " + source + " (visibleWhen): " + e);
                return false;
            }
        }

        internal void Invoke()
        {
            if (!IsVisible()) return;
            try { open(); }
            catch (Exception e) { Debug.LogError("[B.E.P Ex Menu] " + source + " (action): " + e); }
        }
    }

    internal static class MenuCatalog
    {
        private static readonly Dictionary<string, List<MenuButton>> byDirectory =
            new Dictionary<string, List<MenuButton>>(StringComparer.OrdinalIgnoreCase);
        private static readonly FieldInfo assemblyDictionary = AccessTools.Field(typeof(AssemblyManager), "_assemblyDict");

        internal static List<MenuButton> Buttons()
        {
            var result = new List<MenuButton> {
                new MenuButton(ModImage.Load(ModPaths.ModRoot, "ArtWork/FeatureSettings.png", "Feature settings"))
            };
            var mods = Singleton<ModContentManager>.Instance.GetAllMods().Where(mod => mod.activated)
                .OrderBy(mod => mod.invInfo.workshopInfo.uniqueId, StringComparer.Ordinal);
            foreach (var mod in mods)
            {
                string root = mod.dirInfo.FullName;
                if (!byDirectory.TryGetValue(root, out var entries))
                {
                    string owner = mod.invInfo.workshopInfo.uniqueId;
                    entries = Load(root, owner, Path.Combine(root, "BEPFTU.ExtraMenu", "Buttons.xml"));
                    if (string.Equals(root, ModPaths.ModRoot, StringComparison.OrdinalIgnoreCase))
                        foreach (string id in Features.Active)
                            entries.AddRange(Load(root, owner, Path.Combine(root, "BEPFTU.ExtraMenu", id, "Buttons.xml")));
                    byDirectory[root] = entries;
                }
                result.AddRange(entries.Where(b => b.IsVisible()));
            }
            return result;
        }

        internal static void Reset()
        {
            byDirectory.Clear();
        }

        private static List<MenuButton> Load(string root, string owner, string file)
        {
            var entries = new List<MenuButton>();
            if (!File.Exists(file)) return entries;
            try
            {
                var document = new XmlDocument { XmlResolver = null };
                using (var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                    document.Load(reader);
                var xml = document.DocumentElement;
                if (xml == null || xml.Name != "ExMenu" || xml.GetAttribute("version") != "1")
                    throw new FormatException("Expected <ExMenu version=\"1\">.");
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (XmlElement element in xml.SelectNodes("Button"))
                {
                    string id = element.GetAttribute("id").Trim();
                    string source = owner + " / " + file + " [" + id + "]";
                    try
                    {
                        if (id.Length == 0 || ids.Contains(id)) throw new FormatException("Missing or duplicate button id.");
                        var label = element["Label"];
                        if (label == null || (string.IsNullOrWhiteSpace(label.GetAttribute("textId")) &&
                            string.IsNullOrWhiteSpace(label["en"]?.InnerText)))
                            throw new FormatException("Label requires a textId or an English fallback.");
                        var action = element["Action"];
                        if (action == null) throw new FormatException("Missing Action.");
                        var type = OwnerAssembly(root, owner, action.GetAttribute("assembly")).GetType(action.GetAttribute("type"), true);
                        var open = (Action)Bind(type, action.GetAttribute("method"), typeof(Action), typeof(void));
                        var visible = action.HasAttribute("visibleWhen")
                            ? (Func<bool>)Bind(type, action.GetAttribute("visibleWhen"), typeof(Func<bool>), typeof(bool))
                            : null;
                        Sprite icon = ModImage.Load(root, element["Icon"]?.InnerText, source);
                        entries.Add(new MenuButton(label, icon, open, visible, source));
                        ids.Add(id);
                    }
                    catch (Exception e) { Debug.LogWarning("[B.E.P Ex Menu] " + source + ": " + e.Message); }
                }
            }
            catch (Exception e) { Debug.LogWarning("[B.E.P Ex Menu] " + owner + " / " + file + ": " + e.Message); }
            return entries;
        }

        private static Assembly OwnerAssembly(string root, string owner, string name)
        {
            var byOwner = assemblyDictionary?.GetValue(Singleton<AssemblyManager>.Instance) as Dictionary<string, List<Assembly>>;
            if (byOwner != null && byOwner.TryGetValue(owner, out var assemblies))
            {
                var assembly = assemblies.FirstOrDefault(a => a.GetName().Name == name);
                if (assembly != null) return assembly;
            }
            // Hermes loads these files before Ruina builds its per-mod assembly table.
            var directory = Path.GetFullPath(Path.Combine(root, "Assemblies", "HermesAssemblies"));
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic || assembly.GetName().Name != name || string.IsNullOrEmpty(assembly.Location)) continue;
                var loadedFrom = Path.GetDirectoryName(Path.GetFullPath(assembly.Location));
                if (string.Equals(loadedFrom, directory, StringComparison.OrdinalIgnoreCase)) return assembly;
            }
            throw new FormatException("Assembly '" + name + "' was not loaded for " + owner + ".");
        }

        private static Delegate Bind(Type type, string name, Type signature, Type returns)
        {
            var method = type.GetMethod(name ?? "", BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly,
                null, Type.EmptyTypes, null);
            if (!type.IsVisible || method == null || method.ReturnType != returns || method.ContainsGenericParameters)
                throw new FormatException("Expected public static " + returns.Name + " " + type.FullName + "." + name + "().");
            return Delegate.CreateDelegate(signature, method);
        }
    }
}
