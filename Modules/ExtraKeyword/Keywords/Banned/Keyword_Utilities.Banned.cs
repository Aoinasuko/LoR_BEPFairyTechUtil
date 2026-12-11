namespace BEPKeywordSet
{
    public static partial class Keyword_Utilities
    {
        public static bool IsBannedPage(BattleDiceCardModel page) => PageInscription_Adapter.IsBanned(page?.XmlData);
    }
}
