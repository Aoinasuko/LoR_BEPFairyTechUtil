namespace BEPKeywordSet
{
    public static partial class Keyword_Utilities
    {
        /// <summary>Whether the current face of this combat page has an Evolution definition.</summary>
        public static bool IsEvolutionPage(BattleDiceCardModel page) => Page_Keywords.GetEvolution(page?.XmlData?.id) != null;

        /// <summary>Whether this physical card was delivered to a hand by Evolution in this reception.</summary>
        public static bool IsEvolvedPage(BattleDiceCardModel page) => Evolution_Runtime.IsEvolved(page);

        /// <summary>Advance this copy in the owner's hand by one use toward Evolution, without playing it.</summary>
        public static bool AdvanceEvolutionInHand(BattleUnitModel owner, BattleDiceCardModel page) =>
            Evolution_Runtime.AdvanceInHand(owner, page);

        public static int GetEvolutionCount(BattleUnitModel unit, Keyword_CountPeriod period,
            Keyword_CountScope scope = Keyword_CountScope.Self) => Keyword_BattleCounts.Evolutions.Get(unit, period, scope);
    }
}
