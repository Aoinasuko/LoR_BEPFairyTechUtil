using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DeviceOfHermes;

namespace BEPKeywordSet
{
    public static class ExtendedHand_Runtime
    {
        private const string RecollectionId = ExtendedHand_Catalog.RecollectionId;

        private sealed class ExtendedHand_Placement
        {
            internal BattleDiceCardModel Page;
            internal string HandId;
            internal bool Assigned;
        }

        private static ConditionalWeakTable<BattleUnitModel, List<ExtendedHand_Placement>> hands =
            new ConditionalWeakTable<BattleUnitModel, List<ExtendedHand_Placement>>();
        private static ConditionalWeakTable<BattleDiceCardModel, string> playedFrom =
            new ConditionalWeakTable<BattleDiceCardModel, string>();
        private static ConditionalWeakTable<BattleDiceCardModel, string> committedUses =
            new ConditionalWeakTable<BattleDiceCardModel, string>();
        [ThreadStatic] private static BattleDiceCardModel returningToNormal;

        public static event Action<BattleUnitModel> Changed;

        public static List<BattleDiceCardModel> GetPages(BattleUnitModel owner, string handId)
        {
            handId = ExtendedHand_Catalog.NormalizeId(handId);
            var pages = new List<BattleDiceCardModel>();
            if (owner != null && hands.TryGetValue(owner, out var entries))
                foreach (var entry in entries)
                    if (!entry.Assigned && entry.HandId == handId) pages.Add(entry.Page);
            return pages;
        }

        public static string GetHandId(BattleUnitModel owner, BattleDiceCardModel page)
        {
            var entry = Find(owner, page);
            return entry != null && !entry.Assigned ? entry.HandId : null;
        }

        private static ExtendedHand_Placement Find(BattleUnitModel owner, BattleDiceCardModel page) =>
            owner != null && page != null && hands.TryGetValue(owner, out var entries)
                ? entries.Find(entry => entry.Page == page) : null;

        internal static bool IsAssigned(BattleUnitModel owner, BattleDiceCardModel page) =>
            Find(owner, page)?.Assigned == true;

        private static bool IsAuthorHand(string handId) => !string.IsNullOrEmpty(handId) &&
            handId != RecollectionId && ExtendedHand_Catalog.Find(handId) != null;

        public static bool MoveTo(BattleUnitModel owner, BattleDiceCardModel page, string handId)
        {
            handId = ExtendedHand_Catalog.NormalizeId(handId);
            if (ExtendedHand_Catalog.Find(handId) == null || owner?.allyCardDetail == null || page == null ||
                (page.owner != null && page.owner != owner) || BattleFeatureHooks.IsReserved(page) ||
                DeckExtension.Reserved(owner.allyCardDetail).Contains(page)) return false;
            if (handId == RecollectionId)
            {
                if (owner.bufListDetail == null) return false;
                if (BattleFeatureHooks.Remaining(owner, page).HasValue) return true;
                int wait = BattleFeatureHooks.WaitTurns(page.GetID());
                RememberOrigin(page, GetHandId(owner, page));
                BattleFeatureHooks.Wait?.Invoke(owner, page, wait);
                return BattleFeatureHooks.Remaining(owner, page).HasValue;
            }
            if (GetHandId(owner, page) == RecollectionId) return false;
            return Store(owner, page, handId);
        }

        public static BattleDiceCardModel AddNew(BattleUnitModel owner, LorId pageId, string handId)
        {
            handId = ExtendedHand_Catalog.NormalizeId(handId);
            if (owner?.allyCardDetail == null || pageId == null || ExtendedHand_Catalog.Find(handId) == null ||
                (handId == RecollectionId && owner.bufListDetail == null)) return null;
            var print = ItemXmlDataList.instance.GetCardItem(pageId, true);
            if (print?.Spec == null || print.isError) return null;
            var page = BattleDiceCardModel.CreatePlayingCard(print);
            page.owner = owner;
            var ability = page.CreateDiceCardSelfAbilityScript();
            if (ability != null && !ability.BeforeAddToHand(owner, page)) return null;
            ability?.OnAddToHand(owner);
            return MoveTo(owner, page, handId) ? page : null;
        }

        internal static bool MoveToRecollection(BattleUnitModel owner, BattleDiceCardModel page)
        {
            var origin = GetHandId(owner, page);
            if (origin != null && origin != RecollectionId) RememberOrigin(page, origin);
            return Store(owner, page, RecollectionId);
        }

        private static bool Store(BattleUnitModel owner, BattleDiceCardModel page, string handId)
        {
            if (owner?.allyCardDetail == null || page == null || (page.owner != null && page.owner != owner)) return false;
            page.owner = owner;
            var deck = owner.allyCardDetail;
            DeckExtension.Hand(deck).RemoveAll(other => other == page);
            BattleFeatureHooks.RemoveFromSourcePiles(deck, page);
            ExtendedHand_CardPiles.UseOrdinaryPiles(owner, page);
            var entry = Find(owner, page);
            if (entry?.HandId == handId && !entry.Assigned) return true;
            var entries = hands.GetOrCreateValue(owner);
            var placement = new ExtendedHand_Placement { Page = page, HandId = handId };
            if (entry == null) entries.Add(placement);
            else entries[entries.IndexOf(entry)] = placement;
            ExtendedHand_Scripts.Transferred(owner, page, entry?.HandId, handId);
            Changed?.Invoke(owner);
            return true;
        }

        public static bool ReturnToHand(BattleUnitModel owner, BattleDiceCardModel page)
        {
            var id = GetHandId(owner, page);
            return id != null && id != RecollectionId && !BattleFeatureHooks.IsReserved(page) && ReturnNormal(owner, page);
        }

        internal static bool ReturnFromRecollection(BattleUnitModel owner, BattleDiceCardModel page)
        {
            if (GetHandId(owner, page) != RecollectionId) return false;
            if (!playedFrom.TryGetValue(page, out string origin) || !IsAuthorHand(origin))
                origin = ExtendedHand_Catalog.GetDefaultHand(page.GetID());
            if (!IsAuthorHand(origin)) return ReturnNormal(owner, page);
            page.CreateDiceCardSelfAbilityScript()?.OnAddToHand(owner);
            return Store(owner, page, origin);
        }

        private static bool ReturnNormal(BattleUnitModel owner, BattleDiceCardModel page)
        {
            var source = Find(owner, page);
            var previous = returningToNormal;
            returningToNormal = page;
            try { owner.allyCardDetail.AddCardToHand(page); }
            finally { returningToNormal = previous; }
            var ordinary = DeckExtension.Hand(owner.allyCardDetail);
            if (!ordinary.Contains(page)) return false;
            var current = Find(owner, page);
            if (current != null && current != source)
            {
                // Native OnAddToHand runs before insertion and can send this copy elsewhere.
                ordinary.Remove(page);
                return false;
            }
            Remove(owner, page);
            return true;
        }

        internal static bool Remove(BattleUnitModel owner, BattleDiceCardModel page)
        {
            var entry = Find(owner, page);
            if (entry == null) return false;
            hands.GetOrCreateValue(owner).Remove(entry);
            ExtendedHand_Scripts.Transferred(owner, page, entry.HandId, null);
            Changed?.Invoke(owner);
            return true;
        }

        internal static void AfterAddToHand(BattleUnitModel owner, BattleDiceCardModel page)
        {
            if (page == returningToNormal || !DeckExtension.Hand(owner.allyCardDetail).Contains(page)) return;
            var id = GetHandId(owner, page);
            string configured = ExtendedHand_Catalog.GetDefaultHand(page.GetID());
            if (id == RecollectionId)
            {
                // A page ability may retrieve a waiting copy before its countdown expires.
                BattleFeatureHooks.ForgetWaiting?.Invoke(owner, page);
                page.exhaust = page.temporary;
                page.costSpended = false;
                if (playedFrom.TryGetValue(page, out var origin) && IsAuthorHand(origin)) configured = origin;
            }
            if (IsAuthorHand(configured)) Store(owner, page, configured);
            else if (id != null) Remove(owner, page);
        }

        internal static bool CanPlay(BattleUnitModel owner, BattleDiceCardModel page)
        {
            if (page == null) return true;
            var id = GetHandId(page.owner ?? owner, page);
            return id == null || ((owner == null || page.owner == owner) && ExtendedHand_Catalog.Find(id)?.CanPlay == true);
        }

        internal static bool CanChoose(BattleDiceCardModel page)
        {
            var id = GetHandId(page?.owner, page);
            return id == null || ExtendedHand_Catalog.Find(id)?.CanChoose == true;
        }

        internal static bool CanIncinerate(BattleUnitModel owner, BattleDiceCardModel page)
        {
            var id = GetHandId(owner, page);
            return id != null && ExtendedHand_Catalog.Find(id)?.CanIncinerate == true;
        }

        internal static void Assigned(BattleUnitModel owner, BattleDiceCardModel page)
        {
            if (page == null) return;
            var entry = Find(owner, page);
            committedUses.Remove(page);
            RememberOrigin(page, entry?.HandId);
            if (entry == null) return;
            entry.Assigned = true;
            Changed?.Invoke(owner);
        }

        private static void RememberOrigin(BattleDiceCardModel page, string id)
        {
            playedFrom.Remove(page);
            if (id != null) playedFrom.Add(page, id);
        }

        internal static void Spent(BattleUnitModel owner, BattleDiceCardModel page)
        {
            var entry = Find(owner, page);
            if (entry?.Assigned != true) return;
            hands.GetOrCreateValue(owner).Remove(entry);
            committedUses.Remove(page);
            committedUses.Add(page, entry.HandId);
            Changed?.Invoke(owner);
        }

        internal static void NotifyUse(BattleUnitModel owner, BattleDiceCardModel page)
        {
            if (page == null || !committedUses.TryGetValue(page, out var id)) return;
            committedUses.Remove(page);
            ExtendedHand_Scripts.Used(owner, id, page);
        }

        internal static void RestoreCanceled(BattleUnitModel owner)
        {
            if (!hands.TryGetValue(owner, out var entries)) return;
            var normal = DeckExtension.Hand(owner.allyCardDetail);
            bool changed = false;
            foreach (var entry in entries)
                if (entry.Assigned && normal.Remove(entry.Page))
                {
                    entry.Assigned = false;
                    changed = true;
                }
            if (changed) Changed?.Invoke(owner);
        }

        internal static List<BattleDiceCardModel> CardsForEvents(List<BattleDiceCardModel> ordinary, BattleUnitModel owner)
        {
            if (!hands.TryGetValue(owner, out var entries)) return ordinary;
            List<BattleDiceCardModel> combined = null;
            foreach (var entry in entries)
            {
                if (entry.Assigned || entry.HandId == RecollectionId) continue;
                if (combined == null) combined = new List<BattleDiceCardModel>(ordinary);
                combined.Add(entry.Page);
            }
            return combined ?? ordinary;
        }

        internal static void CleanUp(BattleUnitModel owner, bool temporaryOnly)
        {
            if (!hands.TryGetValue(owner, out var entries)) return;
            bool changed = false;
            foreach (var entry in entries.ToArray())
            {
                if (entry.HandId == RecollectionId) continue;
                if (temporaryOnly)
                {
                    if (!entry.Page.temporary) continue;
                }
                else
                {
                    if (!entry.Page.exhaust) continue;
                    // The native ranged-page passive can cancel exhaustion and clear this flag.
                    owner.allyCardDetail.ExhaustACardAnywhere(entry.Page);
                    if (!entry.Page.exhaust) continue;
                }
                if (!entries.Remove(entry)) continue;
                ExtendedHand_Scripts.Transferred(owner, entry.Page, entry.HandId, null);
                changed = true;
            }
            if (changed) Changed?.Invoke(owner);
        }

        internal static void Reset()
        {
            hands = new ConditionalWeakTable<BattleUnitModel, List<ExtendedHand_Placement>>();
            playedFrom = new ConditionalWeakTable<BattleDiceCardModel, string>();
            committedUses = new ConditionalWeakTable<BattleDiceCardModel, string>();
            ExtendedHand_Scripts.Reset();
        }
    }
}
