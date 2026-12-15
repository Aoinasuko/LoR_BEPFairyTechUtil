using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;

[assembly: InternalsVisibleTo("BEPFTU.PageAppend")]
[assembly: InternalsVisibleTo("PackageChecks")]

namespace BEPFTU.Base
{
    // These definitions exist only in the loaded library. Keeping the original LorId
    // separates two blank stacks and lets the real definition win on the next load.
    public static class PageProtection
    {
        internal const string AppendId = "bep.pageappend";
        internal const string LegacyAppendId = "aoi.pageappend";
        internal const string ExplorationId = ModPaths.PackageId + ".pageexplorationbattle";
        internal const string PatchId = ModPaths.PackageId + ".pageprotection";
        internal static Func<DiceCardXmlInfo, bool> IsRegistered;
        private static readonly Dictionary<LorId, DiceCardXmlInfo> Blanks = new Dictionary<LorId, DiceCardXmlInfo>();
        private static readonly Dictionary<LorId, BookXmlInfo> Broken = new Dictionary<LorId, BookXmlInfo>();
        private static readonly ConditionalWeakTable<BookXmlInfo, object> BrokenDefinitions =
            new ConditionalWeakTable<BookXmlInfo, object>();
        private static bool English => TextDataModel.CurrentLanguage == "en";

        internal static void Install()
        {
            if (!Harmony.HasAnyPatches(PatchId)) new Harmony(PatchId).PatchAll(typeof(PageProtection).Assembly);
        }

        internal static void Reset()
        {
            Blanks.Clear();
            Broken.Clear();
        }

        internal static void ClearAppendPages()
        {
            foreach (var key in new List<LorId>(Blanks.Keys))
                if (key.packageId == AppendId || key.packageId == LegacyAppendId) Blanks.Remove(key);
        }

        public static bool IsBlank(DiceCardXmlInfo card) => card != null &&
            Blanks.TryGetValue(card.id, out var saved) && ReferenceEquals(card, saved);

        public static bool IsBroken(BookXmlInfo book) => book != null && BrokenDefinitions.TryGetValue(book, out _);

        internal static DiceCardXmlInfo RememberBlank(LorId id)
        {
            if (Blanks.TryGetValue(id, out var card)) return card;
            card = new DiceCardXmlInfo(id)
            {
                workshopName = English ? "Blank Page" : "空白のページ",
                Artwork = "Basic1", Chapter = 1, Rarity = Rarity.Common,
                ScriptDesc = English ? "Restore the source data and reload to recover this page." :
                    "元の機能と素材を有効にしてロードすると復元されます。",
                Spec = new DiceCardSpec { Cost = 0, Ranged = CardRange.Near },
                DiceBehaviourList = new List<DiceBehaviour>
                {
                    new DiceBehaviour { Type = BehaviourType.Def, Detail = BehaviourDetail.Evasion, Min = 1, Dice = 1 }
                }
            };
            Blanks.Add(id, card);
            return card;
        }

        public static BookXmlInfo BrokenBook(LorId id, bool fusion = false)
        {
            var book = new BookXmlInfo
            {
                workshopID = id.packageId, _id = id.id,
                InnerName = fusion ? (English ? "Broken Fused Page" : "壊れた合成ページ") :
                    (English ? "Broken Page" : "壊れたページ"),
                canNotEquip = true, Chapter = 1, Rarity = Rarity.Common,
                CharacterSkin = { "YunUnit1" }, RandomFace = true, speedDiceNumber = 1,
                EquipEffect = new BookEquipEffect { Hp = 1, Break = 1, SpeedMin = 1, Speed = 1,
                    StartPlayPoint = 1, MaxPlayPoint = 1 }
            };
            BrokenDefinitions.Add(book, new object());
            return book;
        }

        // Real definitions have priority, including late registrations and temporary
        // exploration sessions. Never add placeholders to iterable reward catalogs.
        [HarmonyPatch(typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool))]
        internal static class LookupCard
        {
            [HarmonyPriority(Priority.Last)]
            internal static void Postfix(LorId id, ref DiceCardXmlInfo __result)
            {
                if (id == null || (__result != null && !__result.isError)) return;
                if (Blanks.TryGetValue(id, out var card)) __result = card;
                else if (id.packageId == ExplorationId && id.id > 0 && !ExplorationServices.Active)
                    __result = RememberBlank(id);
            }
        }

        [HarmonyPatch(typeof(BookXmlList), nameof(BookXmlList.GetData), typeof(LorId), typeof(bool))]
        internal static class LookupBook
        {
            [HarmonyPriority(Priority.Last)]
            internal static void Postfix(LorId id, ref BookXmlInfo __result)
            {
                if (id == null || (__result != null && !__result.isError) || ExplorationServices.Active) return;
                if (!(id.packageId == ExplorationId && id.id > 0) && !DisabledAppend.IsIngredient(id)) return;
                if (!Broken.TryGetValue(id, out var book)) Broken.Add(id, book = BrokenBook(id));
                __result = book;
            }
        }

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetCardName))]
        private static class DisplayName
        {
            private static void Postfix(LorId cardID, ref string __result)
            {
                if (cardID != null && Blanks.TryGetValue(cardID, out var blank)) __result = blank.workshopName;
            }
        }

        [HarmonyPatch(typeof(UnitDataModel), nameof(UnitDataModel.EquipBook))]
        private static class BlockBrokenEquipment
        {
            private static bool Prefix(BookModel newBook) => !IsBroken(newBook?.ClassInfo);
        }

        // The original key page's package is retained, but a placeholder has a native skin.
        [HarmonyPatch(typeof(SdCharacterUtil), nameof(SdCharacterUtil.CreateSkin))]
        private static class NativeAppearance
        {
            private static bool UsesWorkshopSkin(BookModel book) =>
                book.IsWorkshop && !IsBroken(book.ClassInfo) &&
                (book.BookId.packageId != ExplorationId || book.ClassInfo.skinType == "Custom");

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
                instructions.MethodReplacer(AccessTools.PropertyGetter(typeof(BookModel), nameof(BookModel.IsWorkshop)),
                    typeof(NativeAppearance).Method(nameof(UsesWorkshopSkin)));
        }
    }
}
