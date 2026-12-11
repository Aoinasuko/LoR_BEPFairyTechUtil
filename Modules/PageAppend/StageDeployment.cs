using System.Collections.Generic;
using HarmonyLib;
using LOR_DiceSystem;
using UI;

namespace BEPPageAppend
{
    internal static class StageDeployment
    {
        internal sealed class Violation
        {
            internal readonly UnitDataModel Librarian;
            internal readonly StagePageKind Kind;
            internal readonly string PageName;

            internal Violation(UnitDataModel librarian, StagePageKind kind, string pageName)
            {
                Librarian = librarian;
                Kind = kind;
                PageName = pageName;
            }

            internal string Message => L10n.Format("StageRestrictedLoadout", Librarian.name, L10n.Get("Stage" + Kind), PageName);
        }

        internal static IEnumerable<UnitDataModel> SelectedLibrarians(IList<UnitBattleDataModel> floorRoster)
        {
            if (floorRoster == null) yield break;
            UnitDataModel firstLiving = null;
            bool hasSelection = false;
            foreach (var slot in floorRoster)
            {
                if (slot == null || slot.isDead || slot.unitData == null) continue;
                if (firstLiving == null) firstLiving = slot.unitData;
                if (!slot.IsAddedBattle) continue;
                hasSelection = true;
                yield return slot.unitData;
            }
            // The native deployment list auto-selects the first survivor when empty.
            // Inspect the same fallback without changing the player's selection.
            if (!hasSelection && firstLiving != null) yield return firstLiving;
        }

        private static Violation Inspect(StagePageKind denied, UnitDataModel librarian)
        {
            var book = librarian.bookItem;
            if (book?.ClassInfo == null) return null;
            if ((denied & (StagePageKind.FusedKey | StagePageKind.ForbiddenKey)) != 0 && CoreFusionStore.IsFused(book))
            {
                var kind = CoreFusionStore.IsForbidden(book) ? StagePageKind.ForbiddenKey : StagePageKind.FusedKey;
                if ((denied & kind) != 0) return new Violation(librarian, kind, book.GetName());
            }
            if ((denied & (StagePageKind.InscribedCombat | StagePageKind.ForbiddenCombat)) == 0) return null;
            // Multiple stances can switch decks during the encounter. Single-deck books use
            // index zero, and both native methods resolve fixed decks from their XML.
            var deck = book.IsMultiDeck() ? book.GetCardListFromAllDeck() : book.GetCardListByIndex(0);
            foreach (var card in deck)
            {
                if (card == null || !PageInscriptionApi.IsInscribed(card.id)) continue;
                var kind = CompositionStore.IsForbidden(card) ? StagePageKind.ForbiddenCombat : StagePageKind.InscribedCombat;
                if ((denied & kind) != 0) return new Violation(librarian, kind, card.Name);
            }
            return null;
        }

        internal static Violation Current(StageController controller)
        {
            var denied = StagePageRules.For(controller.GetStageModel()?.ClassInfo?.id);
            if (denied == StagePageKind.None) return null;
            return Find(denied, PageInscriptionApi.GetDeploymentLibrarians(controller));
        }

        internal static Violation Find(StagePageKind denied, IEnumerable<UnitDataModel> librarians)
        {
            foreach (var librarian in librarians)
            {
                if (librarian == null) continue;
                var violation = Inspect(denied, librarian);
                if (violation != null) return violation;
            }
            return null;
        }

        [HarmonyPatch(typeof(UIBattleSettingPanel), nameof(UIBattleSettingPanel.OnClickBattleStart))]
        private static class Preparation
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix()
            {
                var problem = Current(Singleton<StageController>.Instance);
                if (problem == null) return true;
                UIAlarmPopup.instance.SetAlarmText(problem.Message);
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleSceneRoot), nameof(BattleSceneRoot.StartBattle))]
        private static class ForcedStart
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix()
            {
                var problem = Current(Singleton<StageController>.Instance);
                if (problem == null) return true;
                // Forced floor changes can skip preparation entirely. Return to the native
                // editor before the wave starts or the game marks this floor as used.
                Singleton<StageController>.Instance.battleState = StageController.BattleState.Setting;
                GameSceneManager.Instance.OpenBattleSettingUI();
                UIAlarmPopup.instance.SetAlarmText(problem.Message);
                return false;
            }
        }
    }
}
