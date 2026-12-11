using System;
using System.IO;
using DeviceOfHermes.Resource;
using LOR_XML;
using BEPFTU.Base;

namespace BEPKeywordSet
{
    internal static class EffectResources
    {
        internal static void Register(string feature)
        {
            Action<string> load = language =>
            {
                var folder = Path.Combine(ModPaths.ModRoot, "BEPFTU." + feature, "Localize", language == "jp" ? "jp" : "en", "EffectTexts");
                if (!Directory.Exists(folder)) return;
                foreach (string file in Directory.GetFiles(folder, "*.xml"))
                {
                    var texts = Serde.FromXmlFile<BattleEffectTextRoot>(file);
                    if (texts?.effectTextList != null) TextModel.SetBattleEffectTexts(texts.effectTextList, replace: true);
                }
            };
            TextModel.OnLoadLocalize += language => load(language);
            load(TextDataModel.CurrentLanguage);
        }
    }
}
