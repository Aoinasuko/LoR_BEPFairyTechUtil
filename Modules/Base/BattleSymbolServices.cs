using System;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("BEPFTU.CustomBattleSymbol")]

namespace BEPFTU.Base
{
    // PageAppend and Shop can both run without CustomBattleSymbol.
    internal static class BattleSymbolServices
    {
        internal static Func<GiftModel, UnityEngine.Sprite> Icon { get; set; }
        internal static Func<BookModel, int> SymbolBonus { get; set; }
        internal static Func<BookModel, int> ExtendedBonusRequired { get; set; }
        internal static Func<LorId, GiftModel> Resolve { get; set; }
        internal static Func<LorId, bool> IsUnlocked { get; set; }
        internal static Func<bool> CanUnlock { get; set; }
        // Apply at checkout. A non-null result undoes the grant on save failure.
        internal static Func<LorId, Action> Unlock { get; set; }
    }
}
