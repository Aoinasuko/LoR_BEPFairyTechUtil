using System;
using System.Collections.Generic;
using System.Linq;
using Mod;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace BEPFTU.ReceptionList
{
    internal sealed class ReceptionEntry
    {
        internal readonly StageClassInfo Stage;
        internal readonly Sprite Icon;
        internal readonly Sprite IconGlow;
        internal string Name;
        internal bool IsGeneral => Stage.IsNormalInvitation();

        internal ReceptionEntry(StageClassInfo stage, string name)
        {
            Stage = stage;
            Name = name;
            if (string.IsNullOrEmpty(Name) || Name == "Unknown")
                Name = string.IsNullOrEmpty(stage.stageName) ? "#" + stage._id : stage.stageName;
        }

        internal ReceptionEntry(StageClassInfo stage, UIStoryProgressIconSlot slot = null)
            : this(stage, Singleton<StageNameXmlList>.Instance.GetName(stage))
        {
            var sprites = UISpriteDataManager.instance;
            var icon = sprites.GetStoryIcon(stage.storyType);
            if (icon?.icon == null || icon == sprites.GetStoryIcon("None"))
            {
                // A map mod can apply its own sprite directly and leave the XML story type empty.
                var mapIcon = slot?.transform.Find("[Rect]Open/[Rect]OpenIcon");
                var mapImage = mapIcon?.Find("[Image]Icon_content")?.GetComponent<Image>();
                Icon = mapImage?.sprite;
                IconGlow = mapIcon?.Find("[Image]Icon_bg")?.GetComponent<Image>()?.sprite;
                if (Icon == null && stage.id.IsWorkshop()) icon = sprites.GetStoryIcon("Workshop");
            }
            if (Icon == null)
            {
                if (icon?.icon == null || icon == sprites.GetStoryIcon("None")) icon = sprites._questionicon[0];
                Icon = icon.icon;
                IconGlow = icon.iconGlow;
            }
        }
    }

    internal sealed class ReceptionGroup
    {
        internal readonly string Title;
        internal readonly int Chapter;
        internal readonly string PackageId;
        internal readonly List<ReceptionEntry> Entries;

        internal ReceptionGroup(string title, int chapter, string packageId, IEnumerable<ReceptionEntry> entries)
        {
            Title = title;
            Chapter = chapter;
            PackageId = packageId;
            if (string.IsNullOrEmpty(packageId)) entries = entries.OrderBy(entry => entry.IsGeneral);
            Entries = entries.ToList();

            // The game gives several separate receptions the same localized name (e.g. Yun's Office).
            foreach (var duplicates in Entries.GroupBy(entry => entry.Name).Where(group => group.Count() > 1))
            {
                int number = 1;
                foreach (var entry in duplicates)
                    entry.Name += "  " + number++;
            }
        }

        // Filter the already numbered rows. A mod can contain receptions from
        // several chapters even though its group has no chapter of its own.
        internal List<ReceptionEntry> MatchingEntries(string query, int danger)
        {
            if (query.Length == 0 && danger == 0) return Entries;
            bool Contains(string text) => text != null && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            bool wholeGroup = query.Length == 0 || Contains(Title) || Contains(PackageId);
            if (danger == 0 && wholeGroup) return Entries;
            return Entries.FindAll(entry => (danger == 0 || danger == entry.Stage.chapter)
                && (wholeGroup || Contains(entry.Name)));
        }
    }

    internal static class ReceptionCatalog
    {
        internal static List<ReceptionGroup> Build(UIInvitationPanel panel)
        {
            var entries = new List<ReceptionEntry>();
            // All three sources share this exclusion set, before grouping and numbering.
            var seen = HiddenReceptions.ForList();
            int chapter = LibraryModel.Instance.GetChapter();
            // Story slots are authoritative for story progress, including branches supplied by mods.
            var slots = panel.InvCenterStoryPanel.GetComponentsInChildren<UIStoryProgressIconSlot>();
            foreach (var slot in slots.OrderBy(s => s.currentStory))
            {
                if (!slot.isActiveAndEnabled || slot._ischapterIcon || slot._storyData == null) continue;
                if (slot.currentStory == UIStoryLine.TheBlueReverberationPrimary && LibraryModel.Instance.IsBlueClearMidway()) continue;
                for (int i = 0; i < slot._storyData.Count; i++)
                {
                    var stage = slot._storyData[i];
                    if (IsOpen(stage, chapter) && ReceptionSelection.IsMapLevelAvailable(slot, i) && seen.Add(stage.id))
                        entries.Add(new ReceptionEntry(stage, slot));
                }
            }

            foreach (var stage in Singleton<StageClassInfoList>.Instance.GetAllDataList())
            {
                if (!IsOpen(stage, chapter) || stage.stageType != StageType.Invitation || seen.Contains(stage.id)) continue;
                bool workshop = stage.id.IsWorkshop();
                if (!workshop && (!stage.IsNormalInvitation() || stage.chapter < 1)) continue;
                if (!HasBookInvitation(stage.invitationInfo)) continue;
                seen.Add(stage.id);
                entries.Add(new ReceptionEntry(stage));
            }

            foreach (var stage in CustomStoryRoutes.AvailableStages(panel))
                if (seen.Add(stage.id)) entries.Add(new ReceptionEntry(stage));

            var groups = entries.Where(entry => entry.Stage.id.IsBasic()).GroupBy(entry => entry.Stage.chapter)
                .OrderByDescending(group => group.Key)
                .Select(group => new ReceptionGroup(TextDataModel.GetText("ui_maintitle_citystate_" + group.Key),
                    group.Key, string.Empty, group)).ToList();

            var modTitles = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var mod in Singleton<ModContentManager>.Instance.GetAllMods())
            {
                var info = mod?.invInfo?.workshopInfo;
                if (info != null && !string.IsNullOrEmpty(info.uniqueId) && !string.IsNullOrWhiteSpace(info.title) &&
                    (mod.activated || !modTitles.ContainsKey(info.uniqueId)))
                    modTitles[info.uniqueId] = info.title;
            }
            var mods = entries.Where(entry => entry.Stage.id.IsWorkshop()).GroupBy(entry => entry.Stage.workshopID)
                .Select(group => new ReceptionGroup(modTitles.TryGetValue(group.Key, out var name) ? name : group.Key,
                    0, group.Key, group.OrderBy(entry => entry.Stage.chapter).ThenBy(entry => entry.Stage._id)));
            groups.AddRange(mods.OrderBy(group => group.Title, StringComparer.CurrentCulture)
                .ThenBy(group => group.PackageId, StringComparer.Ordinal));
            return groups;
        }

        private static bool IsOpen(StageClassInfo stage, int chapter)
        {
            return stage != null && stage.invitationInfo != null && stage.chapter <= chapter &&
                stage.currentState != StoryState.Close;
        }

        private static bool HasBookInvitation(StageInvitationInfo info)
        {
            if (info.combine == StageCombineType.BookValue) return info.bookNum >= 1 && info.bookNum <= 3;
            return info.combine == StageCombineType.BookRecipe && info.needsBooks != null &&
                info.needsBooks.Count >= 1 && info.needsBooks.Count <= 3;
        }

        internal static string CategoryName(bool general)
        {
            switch (TextDataModel.CurrentLanguage)
            {
                case "jp": return general ? "一般招待" : "ストーリー";
                case "kr": return general ? "일반 초대" : "스토리";
                case "cn": return general ? "普通邀请" : "主线剧情";
                case "trcn": return general ? "一般邀請" : "主線劇情";
                default: return general ? "General invitations" : "Story";
            }
        }
    }
}
