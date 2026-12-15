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

namespace BEPFTU.CustomBattleSymbol
{
    internal sealed class SymbolDefinition
    {
        internal LorId Id;
        internal GiftXmlInfo Info;
        internal SymbolArtwork Artwork;
        internal int Speed, SpeedDice, StartHand, StartLight, MaxLight, PassiveCost;
        internal int SResist, PResist, HResist, SBResist, PBResist, HBResist;
        internal string Name, Description, Condition;
        internal readonly Dictionary<LorId, bool> Rewards = new Dictionary<LorId, bool>();
        internal Type[] Scripts = Array.Empty<Type>();
        internal Type[] GrantScripts = Array.Empty<Type>();
    }

    internal static class Catalog
    {
        private static readonly Dictionary<LorId, SymbolDefinition> Symbols = new Dictionary<LorId, SymbolDefinition>();
        private static readonly Dictionary<int, SymbolDefinition> Runtime = new Dictionary<int, SymbolDefinition>();
        private static bool loaded;
        internal static IEnumerable<SymbolDefinition> All => Symbols.Values;

        internal static SymbolDefinition Find(LorId id) =>
            id != null && Symbols.TryGetValue(id, out var symbol) ? symbol : null;

        internal static SymbolDefinition Find(int nativeId) =>
            Runtime.TryGetValue(nativeId, out var symbol) ? symbol : null;

        internal static SymbolDefinition Find(GiftModel gift)
        {
            if (gift?.ClassInfo == null) return null;
            var symbol = Find(gift.ClassInfo.id);
            return symbol?.Info == gift.ClassInfo ? symbol : null;
        }

        // Native gifts use integers. Keep XML and persisted identities package-qualified.
        // Do not add entries to GetAvailableList, which drives vanilla achievement rewards.
        internal static bool Register(SymbolDefinition symbol, ISet<int> reserved = null)
        {
            if (Symbols.ContainsKey(symbol.Id)) return false;
            var info = symbol.Info;
            if (info.id == 0)
            {
                uint hash = 2166136261;
                foreach (char c in symbol.Id.packageId) hash = unchecked((hash ^ c) * 16777619);
                hash = unchecked((hash ^ (uint)symbol.Id.id) * 16777619);
                info.id = 1000000000 + (int)(hash % 1000000000);
                while (Runtime.ContainsKey(info.id) || reserved?.Contains(info.id) == true) info.id++;
            }
            if (Runtime.ContainsKey(info.id) || reserved?.Contains(info.id) == true) return false;
            Symbols.Add(symbol.Id, symbol);
            Runtime.Add(info.id, symbol);
            return true;
        }

        internal static void Load()
        {
            if (loaded) return;
            try
            {
                var gifts = Singleton<GiftXmlList>.Instance.GetAvailableList();
                if (gifts == null || gifts.Count == 0) return;
                LoadProviders(gifts);
                GrantScripts.Install(new Harmony(Entry.HarmonyId), Symbols.Values);
                loaded = true;
            }
            catch (Exception error)
            {
                // Keep save protection installed even if the game cannot enumerate mods.
                Symbols.Clear();
                Runtime.Clear();
                Warn("Loading battle symbols", error);
            }
        }

        private static void LoadProviders(List<GiftXmlInfo> gifts)
        {
            var reserved = new HashSet<int>(gifts.Select(g => g.id));
            var assemblies = Traverse.Create(Singleton<AssemblyManager>.Instance)
                .Field<Dictionary<string, List<Assembly>>>("_assemblyDict").Value;
            foreach (var mod in Singleton<ModContentManager>.Instance.GetAllMods()
                .Where(m => m.activated).OrderBy(m => m.invInfo.workshopInfo.uniqueId, StringComparer.Ordinal))
            {
                string file = Path.Combine(mod.dirInfo.FullName, "BEPFTU.CustomBattleSymbol", "Symbols.xml");
                if (!File.Exists(file)) continue;
                string package = mod.invInfo.workshopInfo.uniqueId;
                try
                {
                    if (string.IsNullOrWhiteSpace(package)) throw new InvalidDataException("Missing package ID.");
                    var xml = new XmlDocument { XmlResolver = null };
                    using (var reader = XmlReader.Create(file, new XmlReaderSettings
                        { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit })) xml.Load(reader);
                    var root = xml.DocumentElement;
                    if (root?.Name != "BattleSymbols" || root.GetAttribute("version") != "1")
                        throw new InvalidDataException("Expected <BattleSymbols version=\"1\">.");
                    assemblies.TryGetValue(package, out var owned);
                    Type[] types = null;
                    foreach (var entry in root.ChildNodes.OfType<XmlElement>())
                    {
                        try
                        {
                            var symbol = Read(package, entry, gifts, name =>
                            {
                                if (types == null) types = ScriptTypes(owned).ToArray();
                                return types.SingleOrDefault(t => t.Name == name);
                            }, TextDataModel.CurrentLanguage, Path.GetDirectoryName(file));
                            if (!Register(symbol, reserved)) throw new InvalidDataException("Duplicate ID.");
                        }
                        catch (Exception e) { Warn(file + " #" + entry.GetAttribute("id"), e); }
                    }
                }
                catch (Exception e) { Warn(file, e); }
            }
            Debug.Log("[BEPFTU.CustomBattleSymbol] Loaded " + Symbols.Count + " symbols.");
        }

        private static IEnumerable<Type> ScriptTypes(List<Assembly> owned)
        {
            if (owned == null) yield break;
            foreach (var assembly in owned)
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                foreach (var type in types)
                    if (type != null && type.Name.StartsWith("BEPCustomBattleSymbol_", StringComparison.Ordinal))
                        yield return type;
            }
        }

        internal static void Warn(string source, Exception e) =>
            Debug.LogWarning("[BEPFTU.CustomBattleSymbol] " + source + " " + e.GetBaseException().Message);

        private static string Text(XmlElement field, string language)
        {
            if (field == null) return "";
            var first = field.ChildNodes.OfType<XmlElement>().FirstOrDefault();
            return (first == null ? field : field[language ?? "en"] ?? field["en"] ?? first).InnerText.Trim();
        }

        internal static SymbolDefinition Read(string package, XmlElement entry, IList<GiftXmlInfo> gifts,
            Func<string, Type> resolve, string language, string directory)
        {
            if (entry.Name != "Symbol" || !int.TryParse(entry.GetAttribute("id"), NumberStyles.None,
                CultureInfo.InvariantCulture, out int id) || id < 1) throw new InvalidDataException("Expected a positive Symbol id.");
            var name = Text(entry["Name"], language);
            if (name.Length == 0) throw new InvalidDataException("Missing Name.");
            if (!Enum.TryParse(entry.GetAttribute("position"), false, out GiftPosition position) ||
                position == GiftPosition.None || !Enum.IsDefined(typeof(GiftPosition), position))
                throw new InvalidDataException("Invalid position.");

            // Only reuse a prefab from the same body part. No vanilla stats or scripts are copied.
            int? appearance = entry.HasAttribute("appearanceId") ? (int?)XmlConvert.ToInt32(entry.GetAttribute("appearanceId")) : null;
            var source = gifts.FirstOrDefault(g => g.Position == position && !string.IsNullOrEmpty(g.Resource) &&
                (appearance.HasValue ? g.id == appearance.Value : !g.NoAppear && g.id > 0));
            if (source == null) throw new InvalidDataException("No matching appearance for " + position + ".");
            var scripts = new List<Type>();
            var grants = new List<Type>();
            foreach (var child in entry.ChildNodes.OfType<XmlElement>())
            {
                if (child.Name == "Reward") continue;
                if (child.Name == "Name" || child.Name == "Description" || child.Name == "Condition" ||
                    child.Name == "Stats" || child.Name == "Image")
                {
                    if (entry[child.Name] != child) throw new InvalidDataException("Duplicate " + child.Name);
                    continue;
                }
                if (child.Name != "script" && child.Name != "grantscript")
                    throw new InvalidDataException("Unknown element " + child.Name);
                var list = child.Name == "grantscript" ? grants : scripts;
                string suffix = child.InnerText.Trim();
                var type = resolve("BEPCustomBattleSymbol_" + suffix);
                if (suffix.Length == 0 || type == null || !type.IsVisible || type.IsAbstract || type.ContainsGenericParameters ||
                    !typeof(PassiveAbilityBase).IsAssignableFrom(type) || type.GetConstructor(Type.EmptyTypes) == null ||
                    child.ChildNodes.OfType<XmlElement>().Any() || list.Contains(type))
                    throw new InvalidDataException("Invalid or repeated " + child.Name + " BEPCustomBattleSymbol_" + suffix);
                list.Add(type);
            }
            var stats = entry["Stats"]?.CloneNode(true) as XmlElement;
            int Stat(string key, int min, int max, int fallback = 0)
            {
                if (stats == null || !stats.HasAttribute(key)) return fallback;
                int value = XmlConvert.ToInt32(stats.GetAttribute(key));
                if (value < min || value > max) throw new InvalidDataException(key + " out of range.");
                stats.RemoveAttribute(key);
                return value;
            }
            int resist = Stat("Resist", -5, 5);
            int Resistance(string key) => Stat(key, -5, 5, resist);
            var definition = new SymbolDefinition
            {
                Id = new LorId(package, id), Name = name, Description = Text(entry["Description"], language),
                Artwork = SymbolArtwork.Read(entry["Image"], directory),
                Condition = Text(entry["Condition"], language), Scripts = scripts.ToArray(), GrantScripts = grants.ToArray(),
                Info = new GiftXmlInfo
                {
                    Name = package + ":" + id.ToString(CultureInfo.InvariantCulture),
                    Position = position, Resource = source.Resource,
                    Stat = new GiftStatEffect { Hp = Stat("HP", -9999, 9999), Break = Stat("Break", -9999, 9999) }
                },
                Speed = Stat("Speed", -99, 99), SpeedDice = Stat("SpeedDice", -9, 9), PassiveCost = Stat("PassiveCost", 0, 999),
                StartHand = Stat("StartHand", -9, 9), StartLight = Stat("StartLight", -12, 12), MaxLight = Stat("MaxLight", -12, 12),
                SResist = Resistance("SResist"), PResist = Resistance("PResist"), HResist = Resistance("HResist"),
                SBResist = Resistance("SBResist"), PBResist = Resistance("PBResist"), HBResist = Resistance("HBResist")
            };
            if (stats != null && (stats.HasAttributes || stats.HasChildNodes))
                throw new InvalidDataException("Unknown Stats value " + (stats.HasAttributes ? stats.Attributes[0].Name : stats.InnerXml));
            foreach (XmlElement rule in entry.SelectNodes("Reward"))
            {
                int stage = XmlConvert.ToInt32(rule.GetAttribute("stageId"));
                string provider = rule.HasAttribute("packageId") ? rule.GetAttribute("packageId").Trim() : package;
                if (stage < 1 || provider.Length == 0 || rule.HasChildNodes ||
                    rule.Attributes.Cast<XmlAttribute>().Any(a => a.Name != "stageId" && a.Name != "packageId" &&
                        a.Name != "requireVictory"))
                    throw new InvalidDataException("Invalid Reward. Expected stageId, optional packageId and requireVictory.");
                var key = new LorId(provider == "@origin" ? "" : provider, stage);
                if (definition.Rewards.ContainsKey(key)) throw new InvalidDataException("Duplicate Reward for " + key);
                definition.Rewards.Add(key, rule.HasAttribute("requireVictory") &&
                    XmlConvert.ToBoolean(rule.GetAttribute("requireVictory")));
            }
            return definition;
        }
    }
}
