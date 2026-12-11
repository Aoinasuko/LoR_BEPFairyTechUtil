using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPLibraryShop
{
    [HarmonyPatch]
    internal static class CombatPageCapacity
    {
        internal const int DefaultLimit = 99999;
        private const int OriginalDefault = 150;

        internal static void RaiseDefaultLimits(List<DiceCardXmlInfo> cards)
        {
            if (cards == null) return;
            foreach (var card in cards)
                if (card != null && (card.MaxNum == OriginalDefault || card.MaxNum > DefaultLimit))
                    card.MaxNum = DefaultLimit;
        }

        // Mod initializers can run after the base catalog or before another mod registers its pages.
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ItemXmlDataList), nameof(ItemXmlDataList.InitCardInfo));
            yield return AccessTools.Method(typeof(ItemXmlDataList), nameof(ItemXmlDataList.AddCardInfoByMod));
        }

        private static void Postfix(List<DiceCardXmlInfo> list) => RaiseDefaultLimits(list);

        // Count the current decks on opened floors just as LibraryFloorModel.FeedBook does.
        internal static int Remaining(LorId card, int loose)
        {
            long remaining = (long)DefaultLimit - loose;
            if (remaining <= 0) return 0;
            foreach (var floor in LibraryModel.Instance.GetOpenedFloorList())
            {
                remaining -= floor.GetEquipedCardCount(card);
                if (remaining <= 0) return 0;
            }
            return (int)remaining;
        }
    }
}
