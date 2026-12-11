using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using Mod;
using UnityEngine;

namespace BEPKeywordSet
{
    public static class ExtendedHand_Catalog
    {
        public const string RecollectionId = BattleFeatureHooks.RecollectionId;
        private static readonly List<ExtendedHand_Definition> Ordered = new List<ExtendedHand_Definition>();
        private static readonly Dictionary<string, ExtendedHand_Definition> Types = new Dictionary<string, ExtendedHand_Definition>();
        private static readonly Dictionary<LorId, string> Routes = new Dictionary<LorId, string>();
        private static readonly Dictionary<string, Sprite> Icons = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static string menuIconPath, normalIconPath, framePath;

        public static IReadOnlyList<ExtendedHand_Definition> All { get; } = Ordered.AsReadOnly();
        internal static string NormalizeId(string id) =>
            id == BEPFTU.Base.ModPaths.PackageId + ":recollection" ? RecollectionId : id;

        public static ExtendedHand_Definition Find(string id) =>
            id != null && Types.TryGetValue(NormalizeId(id), out var value) ? value : null;
        public static string GetDefaultHand(LorId page) =>
            page != null && Routes.TryGetValue(page, out var id) && Types.ContainsKey(id) ? id : null;
        internal static Sprite MenuIcon => LoadIcon(menuIconPath);
        internal static Sprite NormalIcon => LoadIcon(normalIconPath);
        internal static Sprite FrameIcon => LoadIcon(framePath);

        internal static void Reload()
        {
            foreach (var sprite in Icons.Values)
            {
                if (sprite == null) continue;
                UnityEngine.Object.Destroy(sprite.texture);
                UnityEngine.Object.Destroy(sprite);
            }
            Icons.Clear();
            Types.Clear();
            Ordered.Clear();
            Routes.Clear();
            var scripts = new ExtendedHand_ScriptTypes();
            menuIconPath = null;
            normalIconPath = null;
            framePath = null;
            foreach (var mod in Singleton<ModContentManager>.Instance.GetAllMods())
            {
                var package = mod.invInfo?.workshopInfo?.uniqueId;
                if (!mod.activated || mod.dirInfo == null || string.IsNullOrWhiteSpace(package)) continue;
                var directory = mod.dirInfo.FullName;
                if (package == BEPFTU.Base.ModPaths.PackageId)
                {
                    var handIcons = Path.Combine(directory, "Resource", "HandIcons");
                    menuIconPath = Path.Combine(handIcons, "Expand.png");
                    normalIconPath = Path.Combine(handIcons, "Normal.png");
                    framePath = Path.Combine(handIcons, "Frame.png");
                }
                var path = Path.Combine(directory, "BEPFTU.ExtraHand", "ExtendedHands.xml");
                if (!File.Exists(path)) continue;
                try
                {
                    var xml = new XmlDocument { XmlResolver = null };
                    using (var reader = XmlReader.Create(path)) xml.Load(reader);
                    if (xml.DocumentElement?.Name != "ExtendedHands") throw new FormatException("Expected <ExtendedHands>.");
                    foreach (XmlElement node in xml.DocumentElement.SelectNodes("Hand"))
                    {
                        try { Register(node, package, directory, scripts); }
                        catch (Exception error) when (IsDefinitionError(error))
                        { Warn(package + " / " + node.GetAttribute("Id") + ": " + error.Message); }
                    }
                }
                catch (Exception error) when (IsDefinitionError(error))
                { Warn(path + ": " + error.Message); }
            }
        }

        private static bool IsDefinitionError(Exception error) => error is FormatException || error is XmlException ||
            error is ArgumentException || error is IOException || error is UnauthorizedAccessException || error is NotSupportedException;

        private static void Register(XmlElement node, string package, string directory, ExtendedHand_ScriptTypes scripts)
        {
            var local = node.GetAttribute("Id").Trim();
            if (local.Length == 0 || local.Contains(":")) throw new FormatException("Id must be a local hand ID.");
            var id = package == BEPFTU.Base.ModPaths.PackageId && local == "recollection" ? RecollectionId : package + ":" + local;
            if (package == BEPFTU.Base.ModPaths.PackageId && id == RecollectionId && !BEPFTU.Base.Features.IsActive("ExtraKeyword")) return;
            if (Types.ContainsKey(id)) throw new FormatException("Duplicate hand ID.");
            bool play = ReadFlag(node, "CanPlay", true);
            bool choose = ReadFlag(node, "CanChoose", play);
            bool incinerate = ReadFlag(node, "CanIncinerate", play);
            var tint = node.GetAttribute("Tint").Trim();
            Color color = Color.white;
            if (tint.Length != 0)
            {
                if (tint[0] != '#' || (tint.Length != 7 && tint.Length != 9) ||
                    !uint.TryParse(tint.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb))
                    throw new FormatException("Tint must be #RRGGBB or #RRGGBBAA.");
                if (tint.Length == 7) rgb = (rgb << 8) | 255;
                color = new Color32((byte)(rgb >> 24), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            }
            var english = node["Name"]?["en"]?.InnerText.Trim();
            var japanese = node["Name"]?["jp"]?.InnerText.Trim();
            if (string.IsNullOrEmpty(english)) english = string.IsNullOrEmpty(japanese) ? local : japanese;
            if (string.IsNullOrEmpty(japanese)) japanese = english;
            string icon = node.GetAttribute("Icon").Trim();
            string iconPath = null;
            if (icon.Length != 0)
            {
                var root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                var path = Path.GetFullPath(Path.Combine(root, icon));
                if (Path.IsPathRooted(icon) || !path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    throw new FormatException("Icon must be a path inside the defining mod.");
                iconPath = path;
            }
            var script = node["Script"]?.InnerText.Trim();
            var scriptType = string.IsNullOrEmpty(script) ? null : scripts.Resolve(script, directory);
            if (!string.IsNullOrEmpty(script) && scriptType == null)
                Warn(id + ": could not resolve a unique public BEPExtraHand_" + script + " with a parameterless constructor.");
            var definition = new ExtendedHand_Definition(id, english, japanese, iconPath, play, choose, incinerate, color, script, scriptType);
            Types.Add(id, definition);
            Ordered.Add(definition);
        }

        private static bool ReadFlag(XmlElement node, string attribute, bool fallback)
        {
            if (!node.HasAttribute(attribute)) return fallback;
            if (bool.TryParse(node.GetAttribute(attribute).Trim(), out bool value)) return value;
            throw new FormatException(attribute + " must be true or false.");
        }

        internal static void ReadPage(XmlElement card, LorId page)
        {
            var node = card["ExtendedHand"];
            if (node == null) return;
            string type = node.GetAttribute("Type").Trim(), package = node.GetAttribute("Pid").Trim();
            string id = (package.Length == 0 ? page.packageId : package) + ":" + type;
            if (type.Length == 0 || type.Contains(":") || id == RecollectionId || !Types.ContainsKey(id))
            {
                Warn(page + ": unknown or reserved ExtendedHand type " + id);
                return;
            }
            Routes[page] = id;
        }

        internal static Sprite LoadIcon(string path)
        {
            if (path == null) return null;
            if (Icons.TryGetValue(path, out var cached)) return cached;
            Texture2D texture = null;
            Sprite sprite = null;
            try
            {
                var bytes = File.ReadAllBytes(path);
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(texture, bytes, true)) throw new FormatException("Invalid icon image.");
                texture.wrapMode = TextureWrapMode.Clamp;
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
            }
            catch (Exception error) when (IsDefinitionError(error) || error is UnityException)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                Warn(path + ": " + error.Message);
            }
            Icons[path] = sprite;
            return sprite;
        }

        private static void Warn(string message) =>
            Singleton<ModContentManager>.Instance.AddWarningLog("[B.E.P Keyword Set] " + message);
    }
}
