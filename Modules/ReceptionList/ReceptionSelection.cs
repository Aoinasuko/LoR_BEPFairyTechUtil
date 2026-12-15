using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using DeviceOfHermes;
using HarmonyLib;
using UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BEPFTU.ReceptionList
{
    internal static class ReceptionSelection
    {
        private static readonly FieldInfo LeftBackground = typeof(UI.UIController).Field("anim_LeftBg");

        // Inventory lookup and the game's (potentially modded) recipe resolvers run on Unity's thread.
        // Do not change any slots while searching: closing the list can cancel this coroutine at a yield.
        internal static IEnumerator Select(UIInvitationPanel panel, StageClassInfo stage, Action<bool, string> finished)
        {
            var search = SelectStage(panel, stage, (selected, message) =>
            {
                if (selected && panel.InvLeftInfoPanel.isActiveAndEnabled &&
                    panel.InvLeftInfoPanel.CurrentShowState != UIInvShowInfoState.None)
                {
                    // Clearing the previous offer and selecting the new one in one frame queues
                    // both ForceOff and FillOn. Leave only the native final show transition queued.
                    var ui = UI.UIController.Instance;
                    var background = (Animator)LeftBackground.GetValue(ui);
                    background.ResetTrigger("ForceOff");
                    background.ResetTrigger("FillOn");
                    ui.SetBgState(UI.UIController.UIBGPhase.All);
                }
                finished(selected, message);
            });
            while (true)
            {
                bool more;
                try { more = search.MoveNext(); }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogError("[ReceptionList] " + ex);
                    finished(false, Message("招待の選択に失敗しました。", "Could not select this reception."));
                    yield break;
                }
                if (!more) yield break;
                yield return search.Current;
            }
        }

        private static IEnumerator SelectStage(UIInvitationPanel panel, StageClassInfo stage, Action<bool, string> finished)
        {
            if (panel != null && stage != null && CustomStoryRoutes.Owns(panel, stage))
            {
                bool opened = CustomStoryRoutes.Select(panel, stage);
                finished(opened, opened ? null : Message("このストーリーは現在選択できません。", "This story is currently unavailable."));
                yield break;
            }
            if (panel == null || stage == null || stage.currentState == StoryState.Close ||
                LibraryModel.Instance.GetChapter() < stage.chapter)
            {
                finished(false, Message("この招待はまだ解放されていません。", "This reception is still locked."));
                yield break;
            }

            foreach (var slot in panel.InvCenterStoryPanel.GetComponentsInChildren<UIStoryProgressIconSlot>())
            {
                if (!slot.isActiveAndEnabled || slot._ischapterIcon || slot._storyData == null) continue;
                int index = slot._storyData.FindIndex(item => item != null && item.id == stage.id);
                if (index < 0) continue;
                bool selected = SelectMapStage(panel, slot, index, stage);
                finished(selected, selected ? null : Message("この招待は現在選択できません。", "This reception is currently unavailable."));
                yield break;
            }

            bool workshop = stage.id.IsWorkshop();
            var right = panel.InvRightMainPanel;
            var current = right.GetAppliedBookModel();
            if (current.Count > 0 && Matches(stage, workshop, current))
            {
                FinishOffer(panel, stage, workshop, current, finished);
                yield break;
            }

            var info = stage.invitationInfo;
            if (info.combine == StageCombineType.BookRecipe)
            {
                var needed = info.needsBooks;
                var requested = needed.Select(id => Singleton<DropBookXmlList>.Instance.GetData(id)).ToList();
                var inventory = Singleton<DropBookInventoryModel>.Instance;
                var missing = requested.Where(book => book.isError || inventory.GetBookCount(book.id) < 1).ToList();
                if (missing.Count > 0)
                {
                    string names = string.Join(" / ", missing.Select(book => book.Name));
                    finished(false, Message(names + "が不足しています。", "Missing required books: " + names));
                    yield break;
                }
                if (needed.Count >= 1 && needed.Count <= 3 && needed.Distinct().Count() == needed.Count)
                {
                    // LorId orders by package as a tiebreaker. The native recipe resolver sorts
                    // only numeric IDs and then reverses. Try both orders for same-numbered mod books.
                    bool matches = Matches(stage, workshop, requested);
                    if (!matches && requested.Select(b => b._id).Distinct().Count() < needed.Count)
                    {
                        requested.Reverse();
                        matches = Matches(stage, workshop, requested);
                    }
                    if (matches)
                    {
                        FinishOffer(panel, stage, workshop, requested, finished);
                        yield break;
                    }
                }
            }
            else if (info.combine == StageCombineType.BookValue)
            {
                var inventory = Singleton<DropBookInventoryModel>.Instance;
                var books = inventory.GetBookList_invitationBookList().Distinct()
                    .Where(id => inventory.GetBookCount(id) > 0)
                    .Select(id => Singleton<DropBookXmlList>.Instance.GetData(id))
                    .Where(book => !book.isError).OrderBy(Value)
                    .ThenByDescending(book => book.chapter == stage.chapter)
                    .ThenByDescending(book => inventory.GetBookCount(book.id)).ToList();
                var timer = Stopwatch.StartNew();
                foreach (var offer in ValueOffers(stage, books))
                {
                    if (Matches(stage, workshop, offer))
                    {
                        FinishOffer(panel, stage, workshop, offer, finished);
                        yield break;
                    }
                    if (timer.ElapsedMilliseconds >= 4)
                    {
                        yield return null;
                        timer.Restart();
                    }
                }
            }
            finished(false, Message("手持ちの本では、この招待の条件を満たせません。",
                "No combination of your books matches this reception."));
        }

        internal static bool IsMapLevelAvailable(UIStoryProgressIconSlot slot, int index)
        {
            if (slot._storyData == null || index < 0 || index >= slot._storyData.Count) return false;
            if (slot.IconLevels != null && index < slot.IconLevels.Length)
            {
                var level = slot.IconLevels[index];
                if (level.root != null && level.root.activeSelf)
                    return level.selectable != null && level.selectable.interactable;
            }
            // Some map mods expose a single bookless reception on the main button itself.
            var stage = slot._storyData[index];
            return slot._storyData.Count == 1 && stage != null && stage.id.IsWorkshop() &&
                stage.invitationInfo?.combine == StageCombineType.BookSpecial && stage.invitationInfo.needsBooks.Count == 0 &&
                slot.Selectable != null && slot.Selectable.interactable;
        }

        private static bool SelectMapStage(UIInvitationPanel panel, UIStoryProgressIconSlot slot, int index, StageClassInfo stage)
        {
            if (!IsMapLevelAvailable(slot, index) ||
                slot.currentStory == UIStoryLine.TheBlueReverberationPrimary && LibraryModel.Instance.IsBlueClearMidway())
                return false;

            panel.InvRightMainPanel.SetCustomInvToggle(false);
            if (panel.CurrentPhaseState != UIInvitationPhaseState.Story)
                panel.SetPhaseState(UIInvitationPhaseState.Story);
            bool hasLevel = slot.IconLevels != null && index < slot.IconLevels.Length &&
                slot.IconLevels[index].root != null && slot.IconLevels[index].root.activeSelf;
            if (!hasLevel)
            {
                if (panel.CurrentStage?.id != stage.id)
                    slot.Selectable.OnSubmit(new PointerEventData(EventSystem.current));
                return panel.CurrentStage?.id == stage.id;
            }
            if (panel.InvCenterStoryPanel.currentSlot != slot)
                slot.OnPointerClick(new PointerEventData(EventSystem.current));
            if (panel.InvCenterStoryPanel.currentSlot != slot) return false;
            // Endgame nodes and some Workshop nodes select the level in their main click handler.
            // A refresh may have rebuilt the stage object since the list was opened.
            if (panel.CurrentStage?.id != stage.id)
                slot.OnPointerClickLevelIcon(index);
            return panel.CurrentStage?.id == stage.id;
        }

        private static int Value(DropBookXmlInfo book) => book.bookvalue != 0 ? book.bookvalue : book.chapter;

        private static IEnumerable<List<DropBookXmlInfo>> ValueOffers(StageClassInfo stage, List<DropBookXmlInfo> books)
        {
            var info = stage.invitationInfo;
            // The vanilla Canard reception is also returned as a fallback for other book counts.
            bool fallback = stage.id == 100001;
            for (int count = 1; count <= 3; count++)
            {
                if (count != info.bookNum && !fallback) continue;
                double minimum = fallback ? double.NegativeInfinity : count * (info.bookValue - .001f);
                double maximum = double.PositiveInfinity;
                if (!stage.id.IsWorkshop())
                {
                    foreach (var candidate in Singleton<StageClassInfoList>.Instance.GetAllDataList())
                    {
                        if (candidate == stage || !candidate.id.IsBasic() || candidate.stageType != StageType.Invitation) continue;
                        var other = candidate.invitationInfo;
                        if (other == null || other.combine != StageCombineType.BookValue || other.bookNum != count) continue;
                        if (count != info.bookNum || other.bookValue > info.bookValue)
                            maximum = Math.Min(maximum, count * (other.bookValue - .001f));
                    }
                }
                foreach (var offer in Offers(books, new List<DropBookXmlInfo>(count), 0, count, 0, minimum, maximum))
                    yield return offer;
            }
        }

        // The native invitation picker accepts a particular book ID in at most one slot.
        // Bound each sorted branch by the lowest/highest values still possible.
        private static IEnumerable<List<DropBookXmlInfo>> Offers(List<DropBookXmlInfo> books, List<DropBookXmlInfo> offer,
            int start, int remaining, double sum, double minimum, double maximum)
        {
            for (int i = start; i <= books.Count - remaining; i++)
            {
                double smallest = sum;
                double largest = sum + Value(books[i]);
                for (int j = 0; j < remaining; j++) smallest += Value(books[i + j]);
                if (smallest >= maximum) yield break;
                for (int j = 1; j < remaining; j++) largest += Value(books[books.Count - j]);
                if (largest < minimum) continue;
                offer.Add(books[i]);
                if (remaining == 1) yield return offer;
                else
                {
                    foreach (var match in Offers(books, offer, i + 1, remaining - 1,
                        sum + Value(books[i]), minimum, maximum))
                        yield return match;
                }
                offer.RemoveAt(offer.Count - 1);
            }
        }

        private static bool Matches(StageClassInfo stage, bool workshop, List<DropBookXmlInfo> books)
        {
            var resolver = Singleton<StageClassInfoList>.Instance;
            if (!workshop) return resolver.GetDataFromBooks(books)?.id == stage.id;
            var candidates = resolver.GetWorkshopDataFromBooks(books);
            return candidates != null && candidates.Exists(candidate => candidate != null && candidate.id == stage.id);
        }

        private static void FinishOffer(UIInvitationPanel panel, StageClassInfo stage, bool workshop,
            List<DropBookXmlInfo> books, Action<bool, string> finished)
        {
            bool selected = false;
            try
            {
                var right = panel.InvRightMainPanel;
                if (panel.InvCenterStoryPanel.currentSlot != null)
                    panel.InvCenterStoryPanel.currentSlot.OnPointerClickOpenFrame();
                panel.SetApplyState(null);
                right.SetCustomInvToggle(workshop);
                for (int i = 0; i < books.Count; i++)
                    right.invitationbookSlots[i].ApplySlotid(books[i].id, true);
                right.CustomInvPanel.Close();
                // This is also how the native Workshop chooser disambiguates several matching recipients.
                right.SetSelectedCustomNormalStage(stage);
                selected = right.GetBookRecipe()?.id == stage.id;
            }
            finally
            {
                if (!selected)
                {
                    panel.SetApplyState(null);
                    panel.SetPhaseState(UIInvitationPhaseState.Story);
                }
            }
            finished(selected, selected ? null : Message("この組み合わせでは別の招待が優先されます。",
                "Another reception takes precedence for these books."));
        }

        private static string Message(string japanese, string english) =>
            TextDataModel.CurrentLanguage == "jp" ? japanese : english;
    }
}
