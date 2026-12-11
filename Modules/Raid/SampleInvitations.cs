using System.Collections.Generic;
using System.IO;
using DeviceOfHermes.Resource;
using HarmonyLib;

namespace BEPRaidBattle
{
    [HarmonyPatch(typeof(StageClassInfoList), nameof(StageClassInfoList.GetWorkshopDataFromBooks))]
    internal static class SampleInvitations
    {
        private static bool watchingLanguage;

        internal static void Register()
        {
            var catalog = Singleton<StageClassInfoList>.Instance;
            // Keep the original stage package so saved clears and third-party unlocks still match.
            if (!catalog.GetAllWorkshopData().ContainsKey(Entry.PackageId))
            {
                string path = Path.Combine(BEPFTU.Base.ModPaths.ModRoot, "BEPFTU.Raid", "StageInfo.xml");
                var stages = Serde.FromXmlFile<StageXmlRoot>(path)?.list;
                if (stages == null || stages.Count == 0) throw new InvalidDataException("Could not load " + path);
                foreach (var stage in stages)
                {
                    stage.workshopID = Entry.PackageId;
                    stage.InitializeIds(Entry.PackageId);
                    foreach (var story in stage.storyList)
                    {
                        story.packageId = Entry.PackageId;
                        story.valid = true;
                    }
                }
                catalog.AddStageByMod(Entry.PackageId, stages);
            }
            Localize(TextDataModel.CurrentLanguage);
            if (watchingLanguage) return;
            TextModel.OnLoadLocalize += Localize;
            watchingLanguage = true;
        }

        private static void Localize(string language)
        {
            if (!Singleton<StageClassInfoList>.Instance.GetAllWorkshopData().TryGetValue(Entry.PackageId, out var stages)) return;
            foreach (var stage in stages)
            {
                var key = Entry.PackageId + ".Stage" + stage._id;
                var name = RaidText.Local(language, key) ?? RaidText.Local("en", key);
                if (name != null) TextModel.SetStageName(stage.id, name, true);
            }
        }

        // These three receptions originally shipped under the separate XML-only package ID.
        internal static bool IsLegacySample(string package, int id) =>
            package == "bep.bepraidbattle.samples" && id >= 1 && id <= 3;

        internal static bool IsBundledSample(StageClassInfo stage, int id) =>
            stage != null && stage.workshopID == Entry.PackageId && stage._id == id;

        private static void Postfix(List<StageClassInfo> __result)
        {
            if (__result == null || __result.Count < 2) return;
            // Native code returns a new list of matches. Leave the original stage IDs in the database for saves.
            for (int i = __result.Count - 1; i >= 0; i--)
            {
                var stage = __result[i];
                if (stage != null && IsLegacySample(stage.workshopID, stage._id) &&
                    __result.Exists(other => IsBundledSample(other, stage._id))) __result.RemoveAt(i);
            }
        }
    }
}
