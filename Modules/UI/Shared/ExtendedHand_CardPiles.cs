using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static class ExtendedHand_CardPiles
    {
        private static readonly ConditionalWeakTable<BattleDiceCardModel, object> Ordinary =
            new ConditionalWeakTable<BattleDiceCardModel, object>();
        private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardXmlInfo> Original =
            AccessTools.FieldRefAccess<BattleDiceCardModel, DiceCardXmlInfo>("_originalXmlData");

        internal static void UseOrdinaryPiles(BattleUnitModel owner, BattleDiceCardModel page)
        {
            RemoveSpecial(owner, page);
            Ordinary.GetValue(page, _ => new object());
            Normalize(page.XmlData);
            Normalize(Original(page));
        }

        private static void Normalize(DiceCardXmlInfo face) => face?.optionList?.RemoveAll(option =>
            option == CardOption.EGO || option == CardOption.EgoPersonal || option == CardOption.Personal);

        internal static void NormalizeFlipped(BattleDiceCardModel card)
        {
            if (!Ordinary.TryGetValue(card, out _)) return;
            Normalize(card.XmlData);
            Normalize(Original(card));
        }

        // E.G.O. cooldown tables keep the physical card. Removing by ID would also
        // remove other copies with the same print.
        private static readonly FieldInfo[] Personal = Fields(typeof(BattlePersonalEgoCardDetail), "_cardsAll", "_cardInHand", "_cardInReserved", "_cardInUse");
        private static readonly FieldInfo[] Floor = Fields(typeof(SpecialCardListModel), "_cardInHand", "_cardInReserved", "_cardInUse");
        private static readonly FieldInfo[] ByFloor = Fields(typeof(SpecialCardListModel), "_cardSelectedDataByFloor", "_cardHandedDataByFloor");

        private static FieldInfo[] Fields(System.Type type, params string[] names) =>
            System.Array.ConvertAll(names, name => AccessTools.Field(type, name));

        private static void Remove(object detail, FieldInfo[] fields, BattleDiceCardModel page)
        {
            foreach (var field in fields) ((List<BattleDiceCardModel>)field.GetValue(detail))?.RemoveAll(other => other == page);
        }

        internal static void RemoveSpecial(BattleUnitModel owner, BattleDiceCardModel page)
        {
            if (page.XmlData.IsPersonal() && owner.personalEgoDetail != null) Remove(owner.personalEgoDetail, Personal, page);
            if (!page.XmlData.IsFloorEgo()) return;
            var floor = Singleton<SpecialCardListModel>.Instance;
            Remove(floor, Floor, page);
            foreach (var field in ByFloor)
            {
                var byFloor = (Dictionary<SephirahType, List<BattleDiceCardModel>>)field.GetValue(floor);
                if (byFloor == null) continue;
                foreach (var pages in byFloor.Values) pages?.RemoveAll(other => other == page);
            }
        }
    }
}
