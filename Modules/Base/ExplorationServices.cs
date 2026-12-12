using System;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("BEPFTU.PageExplorationBattle")]

namespace BEPFTU.Base
{
    // Shop is optional. Both features use the same exchange rate, including when
    // sale proceeds have to wait for the next shop-enabled session.
    public static class ExplorationServices
    {
        public static bool Active { get; internal set; }
        internal static Action<int> DepositAndSave { get; set; }

        internal static int SalePrice(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Uncommon: return 2;
                case Rarity.Rare: return 5;
                case Rarity.Unique: return 10;
                default: return 1;
            }
        }
    }
}
