using System;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("BEPFTU.PageExplorationBattle")]

namespace BEPFTU.Base
{
    // Shop is optional. Exploration can accrue sale proceeds while it is disabled.
    public static class ExplorationServices
    {
        public static bool Active { get; internal set; }
        internal static Action<int> DepositAndSave { get; set; }

        // Exploration victory rewards apply their own threat multiplier to the base rates.
        internal static int BasePoints(Rarity rarity) => Price(rarity, 1, 2, 5, 10);

        internal static int PageSalePrice(int chapter, Rarity rarity)
        {
            // Chapter belongs to the page itself. Modded and unspecified chapters
            // outside the seven native levels use the lowest tier.
            switch (chapter)
            {
                case 3:
                case 4: return Price(rarity, 2, 4, 10, 20);
                case 5:
                case 6: return Price(rarity, 3, 6, 20, 50);
                case 7: return Price(rarity, 5, 10, 30, 100);
                default: return BasePoints(rarity);
            }
        }

        private static int Price(Rarity rarity, int common, int uncommon, int rare, int unique)
        {
            switch (rarity)
            {
                case Rarity.Common: return common;
                case Rarity.Uncommon: return uncommon;
                case Rarity.Rare: return rare;
                case Rarity.Unique: return unique;
                default: return 1;
            }
        }
    }
}
