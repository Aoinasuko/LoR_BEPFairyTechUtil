using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;
using FloorPages = System.Collections.Generic.Dictionary<SephirahType, System.Collections.Generic.List<BattleDiceCardModel>>;

namespace BEPKeywordSet
{
    internal static class ExtendedHand_CardPiles
    {
        private static readonly ConditionalWeakTable<BattleDiceCardModel, object> Ordinary =
            new ConditionalWeakTable<BattleDiceCardModel, object>();
        private static readonly AccessTools.FieldRef<BattleDiceCardModel, DiceCardXmlInfo> Original =
            typeof(BattleDiceCardModel).FieldRefAccess<DiceCardXmlInfo>("_originalXmlData");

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
        private static readonly AccessTools.FieldRef<SpecialCardListModel, List<BattleDiceCardModel>>[] Floor =
            FloorFields<List<BattleDiceCardModel>>("_cardInHand", "_cardInReserved", "_cardInUse");
        private static readonly AccessTools.FieldRef<SpecialCardListModel, FloorPages>[] ByFloor =
            FloorFields<FloorPages>("_cardSelectedDataByFloor", "_cardHandedDataByFloor");

        private static AccessTools.FieldRef<SpecialCardListModel, T>[] FloorFields<T>(params string[] names) =>
            System.Array.ConvertAll<string, AccessTools.FieldRef<SpecialCardListModel, T>>(names,
                name => typeof(SpecialCardListModel).FieldRefAccess<T>(name));

        internal static void RemoveSpecial(BattleUnitModel owner, BattleDiceCardModel page)
        {
            var personal = page.XmlData.IsPersonal() ? owner.personalEgoDetail : null;
            bool floorEgo = page.XmlData.IsFloorEgo();
            if (personal == null && !floorEgo) return;

            System.Predicate<BattleDiceCardModel> samePage = other => other == page;
            if (personal != null)
            {
                DeckExtension.All(personal)?.RemoveAll(samePage);
                DeckExtension.Hand(personal)?.RemoveAll(samePage);
                DeckExtension.Reserved(personal)?.RemoveAll(samePage);
                DeckExtension.Uses(personal)?.RemoveAll(samePage);
            }
            if (!floorEgo) return;
            var floor = Singleton<SpecialCardListModel>.Instance;
            foreach (var field in Floor) field(floor)?.RemoveAll(samePage);
            foreach (var field in ByFloor)
            {
                var byFloor = field(floor);
                if (byFloor == null) continue;
                foreach (var pages in byFloor.Values) pages?.RemoveAll(samePage);
            }
        }
    }
}
