using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using Mod;
using UI;
using UnityEngine;

namespace BEPRaidBattle
{
    internal sealed class RaidChoice
    {
        internal StageClassInfo Stage;
        internal string Label;
        internal string StageName;
        internal string Tag;
        internal Sprite Icon;
        internal RaidRewardRules Rewards;
        internal List<LorId> RequiredClears;

        internal LorId Key => Stage.id;
        internal bool IsUnlocked => RequiredClears.All(RaidProgress.IsCleared);

        internal string MissingRequirements(List<RaidChoice> choices)
        {
            return string.Join(TextDataModel.CurrentLanguage == "jp" ? "、" : ", ",
                RequiredClears.Where(key => !RaidProgress.IsCleared(key))
                    .Select(key => choices.Find(choice => choice.Key == key)?.Label ?? (key.packageId + "/" + key.id)));
        }
    }

    internal readonly struct RaidRewardRules
    {
        internal readonly bool AbnormalityPerFloor;
        internal readonly bool EgoPerFloor;
        internal readonly int EmotionCoinsPerScene;
        internal readonly bool RequireStageOpen;

        private RaidRewardRules(bool abnormalityPerFloor, bool egoPerFloor, int emotionCoinsPerScene, bool requireStageOpen)
        {
            AbnormalityPerFloor = abnormalityPerFloor;
            EgoPerFloor = egoPerFloor;
            EmotionCoinsPerScene = emotionCoinsPerScene;
            RequireStageOpen = requireStageOpen;
        }

        internal static RaidRewardRules Read(XmlElement raid)
        {
            var elements = raid.SelectNodes("Rewards");
            if (elements.Count > 1) throw new InvalidDataException("Expected at most one <Rewards> per <Raid>.");
            var rewards = (XmlElement)elements[0];
            var coins = raid.SelectNodes("EmotionCoinsPerScene");
            // Each coin invokes the game's passive and E.G.O. hooks synchronously during Scene setup.
            byte count = 0;
            if (coins.Count > 1)
                throw new InvalidDataException("Expected at most one <EmotionCoinsPerScene> per <Raid>.");
            if (coins.Count == 1 && !byte.TryParse(coins[0].InnerText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out count))
                throw new InvalidDataException("Expected an integer from 0 to 255 in <EmotionCoinsPerScene>.");
            return new RaidRewardRules(IsPerFloor(rewards, "abnormality"), IsPerFloor(rewards, "ego"), count,
                string.Equals(raid.GetAttribute("requireStageOpen").Trim(), "true", StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsPerFloor(XmlElement rewards, string attribute)
        {
            string value = rewards?.GetAttributeNode(attribute)?.Value.Trim();
            if (value == null || string.Equals(value, "Shared", StringComparison.OrdinalIgnoreCase)) return false;
            if (string.Equals(value, "PerFloor", StringComparison.OrdinalIgnoreCase)) return true;
            throw new InvalidDataException("Invalid Rewards " + attribute + "='" + value + "'. Expected Shared or PerFloor.");
        }
    }

    internal static class RaidCatalog
    {
        internal static List<RaidChoice> Read()
        {
            var choices = new List<RaidChoice>();
            var packages = Singleton<ModContentManager>.Instance.GetAllMods().Where(m => m.activated)
                .OrderByDescending(m => m.invInfo.workshopInfo.uniqueId == BEPFTU.Base.ModPaths.PackageId)
                .ThenBy(m => m.invInfo.workshopInfo.uniqueId, StringComparer.Ordinal);
            foreach (var mod in packages)
            {
                string owner = mod.invInfo.workshopInfo.uniqueId;
                if (owner == BEPFTU.Base.ModPaths.PackageId) owner = Entry.PackageId;
                string path = Path.Combine(mod.dirInfo.FullName, "BEPFTU.Raid", "Raids.xml");
                if (!File.Exists(path)) continue;
                try
                {
                    var xml = new XmlDocument { XmlResolver = null };
                    using (var reader = XmlReader.Create(path, new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit }))
                        xml.Load(reader);
                    if (xml.DocumentElement?.Name != "RaidBattles" || xml.DocumentElement.GetAttribute("version") != "1")
                        throw new InvalidDataException("Expected <RaidBattles version=\"1\">.");
                    var ids = new HashSet<int>();
                    foreach (XmlElement item in xml.DocumentElement.SelectNodes("Raid"))
                    {
                        string rawId = item.GetAttribute("stageId");
                        try
                        {
                            var id = int.Parse(rawId, NumberStyles.None, CultureInfo.InvariantCulture);
                            // The main package sorts before the old standalone samples. Keep its reward rules.
                            if (SampleInvitations.IsLegacySample(owner, id) &&
                                choices.Any(choice => SampleInvitations.IsBundledSample(choice.Stage, id))) continue;
                            var stage = Singleton<StageClassInfoList>.Instance.GetData(new LorId(owner, id));
                            if (stage == null || stage.stageType != StageType.Invitation || stage.waveList.Count == 0)
                                throw new InvalidDataException("Expected a reception in this package.");
                            if (ids.Contains(id)) throw new InvalidDataException("Duplicate stageId.");
                            var rewards = RaidRewardRules.Read(item);
                            if (rewards.RequireStageOpen && stage.currentState == StoryState.Close) continue;
                            var requirements = ReadRequirements(item, stage.id);
                            if (item.SelectNodes("Tag").Count > 1) throw new InvalidDataException("Expected at most one <Tag>.");
                            var tag = ReadText(item["Tag"]) ?? RaidText.Get("Uncategorized");
                            var labels = item["Label"];
                            var label = ReadText(labels);
                            var icon = ReadIcon(mod.dirInfo.FullName, item, stage);
                            choices.Add(new RaidChoice {
                                Stage = stage, Rewards = rewards, Icon = icon,
                                Tag = tag, RequiredClears = requirements,
                                Label = label ?? Singleton<StageNameXmlList>.Instance.GetName(stage),
                                StageName = string.Equals(labels?.GetAttribute("asStageName").Trim(), "true",
                                    StringComparison.OrdinalIgnoreCase) ? label : null
                            });
                            ids.Add(id);
                        }
                        catch (Exception e) { Debug.LogWarning("[B.E.P Raid Battle] " + path + " [" + rawId + "]: " + e.Message); }
                    }
                }
                catch (Exception e) { Debug.LogWarning("[B.E.P Raid Battle] " + path + ": " + e.Message); }
            }
            return choices;
        }

        private static string ReadText(XmlElement element)
        {
            if (element == null) return null;
            string language = TextDataModel.CurrentLanguage;
            var values = new[] { RaidText.Translation(element.GetAttribute("textId")),
                string.IsNullOrEmpty(language) ? null : element[language]?.InnerText, element["en"]?.InnerText,
                element.SelectSingleNode("*") == null ? element.InnerText : null };
            return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();
        }

        private static List<LorId> ReadRequirements(XmlElement raid, LorId self)
        {
            var required = new List<LorId>();
            var unlock = raid["Unlock"];
            if (unlock == null) return required;
            if (raid.SelectNodes("Unlock").Count != 1 || unlock.SelectNodes("*").Count == 0)
                throw new InvalidDataException("Expected one <Unlock> with at least one <Clear stageId=\"…\" />.");
            foreach (XmlElement clear in unlock.SelectNodes("*"))
            {
                if (clear.Name != "Clear" || !int.TryParse(clear.GetAttribute("stageId"), NumberStyles.None,
                    CultureInfo.InvariantCulture, out int id))
                    throw new InvalidDataException("Invalid raid clear prerequisite.");
                string package = clear.HasAttribute("packageId") ? clear.GetAttribute("packageId").Trim() : self.packageId;
                var key = new LorId(package, id);
                if (package.Length == 0 || key == self) throw new InvalidDataException("Empty package or self prerequisite.");
                if (!required.Contains(key)) required.Add(key);
            }
            return required;
        }

        // Native story icons are owned by the game. Custom textures are owned for the lifetime of the list.
        private static readonly List<Sprite> customIcons = new List<Sprite>();

        private static Sprite ReadIcon(string root, XmlElement item, StageClassInfo stage)
        {
            string relative = item["Icon"]?.InnerText.Trim();
            if (string.IsNullOrEmpty(relative))
            {
                string key = item["Icon"]?.GetAttribute("story");
                return UISpriteDataManager.instance.GetStoryIcon(string.IsNullOrEmpty(key) ? stage.storyType : key)?.icon;
            }
            string path = Path.GetFullPath(Path.Combine(root, relative));
            if (Path.IsPathRooted(relative) || !path.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase) || !string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Icon must be a mod-relative PNG.");
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), true)) throw new InvalidDataException("Invalid PNG.");
                texture.wrapMode = TextureWrapMode.Clamp;
                var icon = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
                customIcons.Add(icon);
                return icon;
            }
            catch { UnityEngine.Object.Destroy(texture); throw; }
        }

        internal static void ReleaseIcons()
        {
            foreach (var icon in customIcons)
            {
                UnityEngine.Object.Destroy(icon.texture);
                UnityEngine.Object.Destroy(icon);
            }
            customIcons.Clear();
        }
    }
}
