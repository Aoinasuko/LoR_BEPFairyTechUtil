using System.Linq;

namespace BEPFTU.CustomBattleSymbol
{
    /// <summary>Use the providing mod's package ID and the positive id from Symbols.xml.</summary>
    public static class BattleSymbols
    {
        public static bool IsRegistered(LorId id) => Catalog.Find(id) != null;

        internal static GiftModel CreateGift(LorId id)
        {
            var info = Catalog.Find(id)?.Info;
            return info == null ? null : new GiftModel(info);
        }

        /// <summary>Grant once, unequipped. The next regular library save persists the change.</summary>
        public static bool TryGrant(UnitDataModel unit, LorId id) => Grant(unit, id) != null;

        internal static GiftModel Grant(UnitDataModel unit, LorId id)
        {
            if (unit?.giftInventory == null || !Persistence.Readable) return null;
            var gift = CreateGift(id);
            return gift != null && unit.giftInventory.AddGift(gift) ? gift : null;
        }

        /// <summary>Flag an individual participant for the current reception's result screen.</summary>
        public static bool TryQueueReward(BattleUnitModel unit, LorId id, bool requireVictory = false) =>
            unit?.faction == Faction.Player && TryQueueReward(unit.UnitData, id, requireVictory);

        /// <summary>The same battle data persists across Acts, including after the librarian dies.</summary>
        public static bool TryQueueReward(UnitBattleDataModel unit, LorId id, bool requireVictory = false) =>
            ReceptionRewards.Queue(Singleton<StageController>.Instance, unit, id, requireVictory);

        public static bool TryEquip(UnitDataModel unit, LorId id)
        {
            var inventory = unit?.giftInventory;
            var info = Catalog.Find(id)?.Info;
            if (info == null || inventory == null || !Persistence.Readable) return false;
            var gift = inventory.GetUnequippedList().Find(g => g.ClassInfo == info);
            return gift != null && inventory.Equip(gift);
        }

        public static bool TryUnequip(UnitDataModel unit, LorId id)
        {
            var inventory = unit?.giftInventory;
            var info = Catalog.Find(id)?.Info;
            if (info == null || inventory == null || !Persistence.Readable) return false;
            var gift = inventory.GetEquippedList().Find(g => g.ClassInfo == info);
            return gift != null && inventory.UnEquip(gift);
        }

        public static bool HasSymbol(UnitDataModel unit, LorId id, bool equippedOnly = false)
        {
            var inventory = unit?.giftInventory;
            var info = Catalog.Find(id)?.Info;
            return inventory != null && info != null && (equippedOnly
                ? inventory.GetEquippedList().Exists(g => g.ClassInfo == info)
                : inventory.AlreadyGained(info));
        }

        public static bool HasSymbol(BattleUnitModel unit, LorId id, bool equippedOnly = false) =>
            HasSymbol(unit?.UnitData?.unitData, id, equippedOnly);

        public static bool AnyInLibrary(LorId id, bool equippedOnly = false) =>
            IsRegistered(id) && LibraryModel.Instance.GetOpenedFloorList()
                .Any(floor => floor.GetUnitDataList().Any(unit => HasSymbol(unit, id, equippedOnly)));

        /// <summary>Query the units registered to one faction in the current battle.</summary>
        public static bool AnyInTeam(Faction faction, LorId id, bool equippedOnly = false) =>
            IsRegistered(id) && BattleObjectManager.instance.GetList(faction).Any(unit => HasSymbol(unit, id, equippedOnly));
    }
}
