using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UI;

namespace BEPPageAppend
{
    internal sealed partial class MenuWindow
    {
        private readonly Dictionary<TMP_FontAsset, TMP_FontAsset> scopedFonts = new Dictionary<TMP_FontAsset, TMP_FontAsset>();

        private TMP_FontAsset WithJapaneseFallback(TMP_FontAsset primary) =>
            WithJapaneseFallback(primary, scopedFonts);

        internal static TMP_FontAsset WithJapaneseFallback(TMP_FontAsset primary, Dictionary<TMP_FontAsset, TMP_FontAsset> scopedFonts)
        {
            var fonts = SingletonBehavior<LocalizedFontSetter>.Instance;
            if (primary == null || fonts == null) return primary;
            if (scopedFonts.TryGetValue(primary, out var cached)) return cached;
            var japaneseBody = (TMP_FontAsset)AccessTools.Field(typeof(LocalizedFontSetter), "jpFont_ShipporiMincho").GetValue(fonts);
            var japaneseHeading = (TMP_FontAsset)AccessTools.Field(typeof(LocalizedFontSetter), "jpFont_logoTypeGothic").GetValue(fonts);
            if (primary == japaneseBody || primary == japaneseHeading) return primary;

            var fallbacks = primary.fallbackFontAssetTable == null
                ? new List<TMP_FontAsset>() : new List<TMP_FontAsset>(primary.fallbackFontAssetTable);
            int originalCount = fallbacks.Count;
            if (japaneseBody != null && !fallbacks.Contains(japaneseBody)) fallbacks.Add(japaneseBody);
            if (japaneseHeading != null && !fallbacks.Contains(japaneseHeading)) fallbacks.Add(japaneseHeading);
            if (fallbacks.Count == originalCount) return primary;

            // Only the menu clone owns this list. Its shared native atlas is read-only.
            var copy = Instantiate(primary);
            copy.name = primary.name + " (Page Inscription)";
            copy.atlasPopulationMode = AtlasPopulationMode.Static;
            copy.fallbackFontAssetTable = fallbacks;
            scopedFonts.Add(primary, copy);
            return copy;
        }

        private void SetCardTitleFont(TextMeshProUGUI title)
        {
            if (title == null) return;
            var loader = title.GetComponent<UITextDataLoader>();
            var fonts = SingletonBehavior<LocalizedFontSetter>.Instance;
            if (loader == null || fonts == null)
            {
                title.font = font;
                return;
            }
            // The stock component resets a slot's font in Start and on each activation.
            // This cloned title is localized by the workbench on those same transitions.
            loader.enabled = false;
            fonts.SetLocalizedFont(title, ExMenuActions.FontTypeOf(loader));
            title.font = WithJapaneseFallback(title.font);
        }
    }
}
