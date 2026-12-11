namespace BEPLibraryShop
{
    internal static class ShopText
    {
        internal static string Get(string key, params object[] args) =>
            TextDataModel.GetText(Entry.PackageId + "." + key, args);
    }
}
