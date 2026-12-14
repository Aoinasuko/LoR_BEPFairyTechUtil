using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LOR_DiceSystem;
using UI;

namespace BEPFTU.PageExplorationBattle
{
    internal static class Isolation
    {
        // Resolve individual objects only. No entries are ever appended to the
        // global catalogs used by invitations, crafting recipes, or store offers.
        [HarmonyPatch(typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem), typeof(LorId), typeof(bool))]
        private static class LookupCard
        {
            private static bool Prefix(LorId id, ref DiceCardXmlInfo __result)
            {
                if (!LibrarySession.IsGenerated(id)) return true;
                var cards = Exploration.Active ? Exploration.Session.CardXml : CampaignCatalog.Cards;
                return !cards.TryGetValue(id.id, out __result);
            }
        }

        [HarmonyPatch(typeof(BookXmlList), nameof(BookXmlList.GetData), typeof(LorId), typeof(bool))]
        private static class LookupBook
        {
            private static bool Prefix(LorId id, ref BookXmlInfo __result)
            {
                if (!LibrarySession.IsGenerated(id)) return true;
                var books = Exploration.Active ? Exploration.Session.BookXml : CampaignCatalog.Books;
                return !books.TryGetValue(id.id, out __result);
            }
        }

        // Both the portrait and the battle renderer ask for the starter's
        // package. Resolve just its custom skin under the floor mod's ID.
        [HarmonyPatch(typeof(CustomizingBookSkinLoader), nameof(CustomizingBookSkinLoader.GetWorkshopBookSkinData),
            typeof(string), typeof(string))]
        private static class StarterAppearance
        {
            private static void Prefix(ref string id, string name)
            {
                if (id == ExplorationGenerator.PackageId && name != null && Exploration.Active &&
                    Exploration.Session != null && Exploration.Session.SkinSources.TryGetValue(name, out var source))
                    id = source;
            }
        }

        // Generated pages with a native appearance need no Workshop lookup.
        [HarmonyPatch(typeof(SdCharacterUtil), nameof(SdCharacterUtil.CreateSkin))]
        private static class NativeAppearance
        {
            private static bool UsesWorkshopSkin(BookModel book) =>
                book.IsWorkshop && (!LibrarySession.IsGenerated(book.BookId) || book.ClassInfo.skinType == "Custom");

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
                instructions.MethodReplacer(AccessTools.PropertyGetter(typeof(BookModel), nameof(BookModel.IsWorkshop)),
                    AccessTools.Method(typeof(NativeAppearance), nameof(UsesWorkshopSkin)));
        }

        // Patching GetCardList at startup can make Mono inline GetBasicCardList
        // before other mods patch it. Filter only the copy sent to the inventory UI.
        [HarmonyPatch(typeof(UIInvenCardListScroll), nameof(UIInvenCardListScroll.SetData))]
        private static class VisibleCards
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(ref List<DiceCardItemModel> cards)
            {
                if (!Exploration.Active) return;
                cards = cards.FindAll(row => LibrarySession.IsBasic(row.ClassInfo) ||
                    LibrarySession.IsGenerated(row.GetID()) && Exploration.Session.CardXml.ContainsKey(row.GetID().id));
            }
        }

        [HarmonyPatch(typeof(DeckModel), nameof(DeckModel.AddCardFromInventory))]
        private static class DeckContents
        {
            private static bool Prefix(LorId cardId, ref CardEquipState __result)
            {
                if (!Exploration.Active || LibrarySession.IsBasic(ItemXmlDataList.instance.GetCardItem(cardId)) ||
                    (LibrarySession.IsGenerated(cardId) && Singleton<InventoryModel>.Instance.GetCardCount(cardId) > 0))
                    return true;
                __result = CardEquipState.LackOfCards;
                return false;
            }
        }

        [HarmonyPatch(typeof(UnitDataModel), nameof(UnitDataModel.EquipBook))]
        private static class Equipment
        {
            private static bool Prefix(UnitDataModel __instance, BookModel newBook, bool isEnemySetting) =>
                !Exploration.Active || isEnemySetting || newBook == null || __instance.OwnerSephirah == SephirahType.None ||
                Exploration.Session.Owns(newBook);
        }

        [HarmonyPatch(typeof(LibraryFloorModel), nameof(LibraryFloorModel.UpdateOpenedCount), typeof(int))]
        private static class Roster
        {
            private static void Postfix(LibraryFloorModel __instance)
            {
                if (Exploration.Active) __instance.SetOpenedUnitCount(5);
            }
        }

        // A custom floor can lock its patron's campaign key page via a postfix.
        // In exploration that patron has a regular, editable starter instead.
        [HarmonyPatch(typeof(UnitDataModel), nameof(UnitDataModel.IsChangeItemLock))]
        private static class PatronEquipment
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(UnitDataModel __instance, ref bool __result)
            {
                if (Exploration.Active && __instance.isSephirah &&
                    LibrarySession.IsGenerated(__instance.defaultBook?.BookId) &&
                    !System.Enum.IsDefined(typeof(SephirahType), __instance.OwnerSephirah))
                    __result = __instance.forceItemChangeLock;
            }
        }

        // Floor mods can start a story and consume a one-time unlock in their
        // own prefix, even when the original CheckOpenFloor is skipped.
        [HarmonyPatch(typeof(UIFloorPanel), nameof(UIFloorPanel.OnOpen))]
        private static class CampaignFloorUnlock
        {
            private static void CheckCampaignFloor(UIFloorPanel panel)
            {
                if (!Exploration.Active) panel.CheckOpenFloor();
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
                instructions.MethodReplacer(AccessTools.Method(typeof(UIFloorPanel), nameof(UIFloorPanel.CheckOpenFloor)),
                    AccessTools.Method(typeof(CampaignFloorUnlock), nameof(CheckCampaignFloor)));
        }

        // Late campaign equipment locks and floor quests belong to the main library.
        [HarmonyPatch]
        private static class EquipmentLocks
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UnitDataModel), nameof(UnitDataModel.IsBinahChangeItemLock));
                yield return AccessTools.Method(typeof(UnitDataModel), nameof(UnitDataModel.IsBlackSilenceChangeItemLock));
                yield return AccessTools.Method(typeof(UnitDataModel), nameof(UnitDataModel.IsLockUnit));
                yield return AccessTools.Method(typeof(LibraryModel), nameof(LibraryModel.IsBinahLockedInLibrary));
                yield return AccessTools.Method(typeof(LibraryModel), nameof(LibraryModel.IsBinahLockedInStage));
                yield return AccessTools.Method(typeof(UIFloorPanel), nameof(UIFloorPanel.CheckOpenFloor));
                yield return AccessTools.Method(typeof(UIFloorPanel), nameof(UIFloorPanel.EndBattleInBlueButton));
                yield return AccessTools.Method(typeof(UIFloorPanel), nameof(UIFloorPanel.InitBluePrimaryBattleButton));
                yield return AccessTools.Method(typeof(UI.UIController), nameof(UI.UIController.PrepareBattleBluePrimary));
                yield return AccessTools.Method(typeof(UI.UIController), nameof(UI.UIController.PrepareBattleEndContents));
                yield return AccessTools.Method(typeof(UI.UIController), nameof(UI.UIController.OnClickStartCreatureStage));
            }

            private static bool Prefix() => !Exploration.Active;
        }

        [HarmonyPatch(typeof(UI.UIController), nameof(UI.UIController.CallUIPhase), typeof(UIPhase))]
        private static class LibraryPhases
        {
            private static bool Prefix(UIPhase phase) => !Exploration.Active || phase == UIPhase.Sephirah ||
                phase == UIPhase.Librarian || phase == UIPhase.Main_ItemList || phase == UIPhase.Librarian_CardList ||
                phase == UIPhase.Sepiroth || (Reception.Active && (phase == UIPhase.BattleSetting ||
                phase == UIPhase.BattleResult || phase == UIPhase.DUMMY));
        }

        [HarmonyPatch(typeof(UI.UIController), nameof(UI.UIController.PrepareBattle))]
        private static class OnlyExploration
        {
            private static bool Prefix(StageClassInfo stageInfo) => !Exploration.Active ||
                (Reception.Active && LibrarySession.IsGenerated(stageInfo?.id));
        }

        // Block attempts by other callers to take a native snapshot while the
        // borrowed inventory is visible, even if they bypass SaveManager.
        [HarmonyPatch(typeof(PlatformManager), nameof(PlatformManager.SavePlayData))]
        private static class MainLibraryOnly
        {
            [HarmonyPriority(Priority.First)]
            private static bool Prefix() => !Exploration.Active;
        }
    }
}
