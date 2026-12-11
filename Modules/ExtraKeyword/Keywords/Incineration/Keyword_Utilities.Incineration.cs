namespace BEPKeywordSet
{
    public static partial class Keyword_Utilities
    {
        /// <summary>Whether the current face of this combat page has Incineration.</summary>
        public static bool IsIncinerationPage(BattleDiceCardModel page) => Page_Keywords.HasIncineration(page?.XmlData?.id);

        /// <summary>Whether the page in a librarian's hand can be burned now, regardless of which hand is displayed.</summary>
        public static bool CanIncinerate(BattleDiceCardModel page) => Incineration_Runtime.CanStart(page);

        /// <summary>Checks the specified librarian's actual hand and unreserved Light.</summary>
        public static bool CanIncinerate(BattleUnitModel owner, BattleDiceCardModel page) => Incineration_Runtime.CanStart(owner, page, out _);

        public static int GetIncinerationCount(BattleUnitModel unit, Keyword_CountPeriod period,
            Keyword_CountScope scope = Keyword_CountScope.Self) => Keyword_BattleCounts.Incinerations.Get(unit, period, scope);
    }
}
