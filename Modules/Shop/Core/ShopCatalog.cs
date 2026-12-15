using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;
using DeviceOfHermes.Resource;
using LOR_DiceSystem;
using Mod;
using UnityEngine;

namespace BEPLibraryShop
{
    // Public for the XmlSerializer used by Hermes. Each entry is validated independently.
    [XmlRoot("LibraryShop")]
    public sealed class LibraryShopXml
    {
        [XmlAttribute("version")] public string Version;
        [XmlAnyElement] public XmlElement[] Entries;
    }

    internal enum ShopKind { BattlePage, KeyPage, Accessory, BattleSymbol }

    internal sealed class AccessoryDef
    {
        internal LorId Id, ArtworkCard;
        internal string ScriptId;
        internal AccessoryScripts PackageScripts;
        internal AccessoryScript Script => PackageScripts.Resolve(ScriptId);
        internal Rarity Rarity;
        internal int Chapter = 1;
        internal XmlElement NameText, DescriptionText;
        internal string Name => Localized(NameText);
        internal string Description => Localized(DescriptionText);

        private static string Localized(XmlElement element)
        {
            string id = element.GetAttribute("textId").Trim();
            if (id.Length != 0 && TextDataModel.textDic.TryGetValue(id, out var translated)
                && !string.IsNullOrWhiteSpace(translated))
                return TextDataModel.GetText(id);
            string language = TextDataModel.CurrentLanguage;
            var fallback = element.SelectSingleNode("*");
            if (fallback == null) return string.IsNullOrWhiteSpace(element.InnerText) ? id : element.InnerText.Trim();
            return ((!string.IsNullOrEmpty(language) ? element[language] : null)
                ?? element["en"] ?? element["jp"] ?? fallback).InnerText.Trim();
        }
    }

    internal sealed class Product
    {
        internal LorId OfferId, Id;
        internal ShopKind Kind;
        internal int Price;
        internal int? PurchaseLimit;
        internal int MinimumChapter;
        internal bool RequireGameClear;
        internal readonly HashSet<LorId> RequiredSales = new HashSet<LorId>();

        // A locked or sold-out offer still has a purchase history. Check only
        // its target definition, which may belong to a different mod.
        internal bool HasItemDefinition()
        {
            switch (Kind)
            {
                case ShopKind.BattlePage: return ShopCatalog.IsPresent(ItemXmlDataList.instance.GetCardItem(Id, true));
                case ShopKind.KeyPage: return ShopCatalog.IsPresent(Singleton<BookXmlList>.Instance.GetData(Id));
                case ShopKind.Accessory: return ShopCatalog.HasDefinition(Id);
                case ShopKind.BattleSymbol: return BEPFTU.Base.BattleSymbolServices.Resolve?.Invoke(Id) != null;
                default: return false;
            }
        }

        internal bool MeetsStoryRequirements =>
            (MinimumChapter == 0 || LibraryModel.Instance.GetChapter() >= MinimumChapter) &&
            (!RequireGameClear || LibraryModel.Instance.PlayHistory.Clear_EndcontentsAllStage == 1);

        internal int? RemainingPurchases
        {
            get
            {
                if (!PurchaseLimit.HasValue) return null;
                ShopEconomy.VisibleState.OfferPurchases.TryGetValue(OfferId, out int purchased);
                return Math.Max(0, PurchaseLimit.Value - purchased);
            }
        }
    }

    internal sealed class ShopItem
    {
        internal ShopKind Kind;
        internal LorId Id;
        internal int Price, Count;
        internal DiceCardXmlInfo Card;
        internal BookXmlInfo Book;
        internal AccessoryDef Accessory;
        internal GiftModel Symbol;
        internal Product Offer;
        internal bool IsSaleLocked => Offer != null && !Offer.RequiredSales.IsSubsetOf(ShopEconomy.VisibleState.SoldBattlePages);
    }

    internal static class ShopCatalog
    {
        private static readonly Dictionary<LorId, AccessoryDef> accessories = new Dictionary<LorId, AccessoryDef>();
        private static readonly List<Product> products = new List<Product>();
        internal static IEnumerable<AccessoryDef> Accessories => accessories.Values.Where(def => def.Script != null);
        internal static IEnumerable<Product> Products => products;
        internal static bool IsPresent(DiceCardXmlInfo card) =>
            card != null && !card.isError && !BEPFTU.Base.PageProtection.IsBlank(card);
        internal static bool IsPresent(BookXmlInfo book) =>
            book != null && !book.isError && !BEPFTU.Base.PageProtection.IsBroken(book);
        internal static bool HasDefinition(LorId id) => accessories.ContainsKey(id);
        internal static AccessoryDef FindAccessory(LorId id) =>
            id != null && accessories.TryGetValue(id, out var definition) && definition.Script != null ? definition : null;

        internal static void Reload()
        {
            accessories.Clear();
            products.Clear();
            var mods = Singleton<ModContentManager>.Instance.GetAllMods().Where(m => m.activated)
                .OrderBy(m => m.invInfo.workshopInfo.uniqueId, StringComparer.Ordinal).ToList();
            var offerIds = new HashSet<LorId>();
            foreach (var mod in mods)
            {
                string owner = mod.invInfo.workshopInfo.uniqueId;
                // Bundled offers and accessories keep the same LorIds as the standalone shop.
                if (owner == BEPFTU.Base.ModPaths.PackageId) owner = Entry.PackageId;
                string folder = Path.Combine(mod.dirInfo.FullName, "BEPFTU.Shop");
                var scripts = new AccessoryScripts(owner, mod.dirInfo.FullName);
                Read(Path.Combine(folder, "Accessories.xml"), element =>
                {
                    if (element.Name != "Accessory") throw new InvalidDataException("Expected <Accessory>.");
                    var id = new LorId(owner, Number(element, "id"));
                    var art = element["Artwork"] ?? throw new InvalidDataException("Missing <Artwork>.");
                    if (!Enum.TryParse(Required(element, "rarity"), true, out Rarity rarity))
                        throw new InvalidDataException("Unknown rarity.");
                    var chapterNode = element["Chapter"];
                    int chapter = chapterNode == null ? 1 :
                        int.Parse(chapterNode.InnerText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture);
                    if (chapter < 1 || chapter > 7)
                        throw new InvalidDataException("Chapter must be between 1 and 7.");
                    var definition = new AccessoryDef {
                        Id = id, Rarity = rarity, Chapter = chapter, PackageScripts = scripts,
                        ScriptId = ReadScriptId(element, id.id),
                        ArtworkCard = Reference(art, owner, "cardId"),
                        NameText = RequiredText(element, "Name"), DescriptionText = RequiredText(element, "Description")
                    };
                    accessories.Add(id, definition);
                });
                Read(Path.Combine(folder, "Products.xml"), element =>
                {
                    var product = ReadProduct(element, owner);
                    if (!offerIds.Add(product.OfferId)) throw new InvalidDataException("Duplicate product id.");
                    products.Add(product);
                });
            }
        }

        private static Product ReadProduct(XmlElement element, string owner)
        {
            if (element.Name != "Product") throw new InvalidDataException("Expected <Product>.");
            if (!Enum.TryParse(Required(element, "kind"), true, out ShopKind kind) || !Enum.IsDefined(typeof(ShopKind), kind))
                throw new InvalidDataException("Unknown product kind.");
            var product = new Product { OfferId = new LorId(owner, Number(element, "id")),
                Id = Reference(element, owner, "itemId"), Kind = kind, Price = Number(element, "price") };
            if (product.Price == 0) throw new InvalidDataException("Price must be positive.");
            if (element.HasAttribute("purchaseLimit"))
            {
                product.PurchaseLimit = Number(element, "purchaseLimit");
                if (product.PurchaseLimit == 0) throw new InvalidDataException("purchaseLimit must be positive.");
            }
            ReadUnlock(element, owner, product);
            return product;
        }

        private static string ReadScriptId(XmlElement accessory, int id)
        {
            if (accessory.HasAttribute("script") || accessory["Effect"] != null)
                throw new InvalidDataException("Accessory effects use a <Script>class suffix</Script> element.");
            var nodes = accessory.SelectNodes("Script");
            if (nodes.Count == 0) return id.ToString(CultureInfo.InvariantCulture);
            var node = (XmlElement)nodes[0];
            string suffix = node.InnerText.Trim();
            if (nodes.Count != 1 || node.HasAttributes || node.SelectSingleNode("*") != null ||
                suffix.Length == 0 || suffix.Any(c => c != '_' && !char.IsLetterOrDigit(c)))
                throw new InvalidDataException("Expected one <Script> containing a class suffix (letters, digits, underscores).");
            return suffix;
        }

        private static void ReadUnlock(XmlElement element, string owner, Product product)
        {
            var unlock = element["Unlock"];
            if (unlock == null) return;
            if (element.SelectNodes("Unlock").Count != 1)
                throw new InvalidDataException("Expected at most one <Unlock>.");
            foreach (XmlAttribute attribute in unlock.Attributes)
            {
                switch (attribute.Name)
                {
                    case "chapter":
                        product.MinimumChapter = Number(unlock, "chapter");
                        if (product.MinimumChapter < 1 || product.MinimumChapter > 7)
                            throw new InvalidDataException("Unlock chapter must be between 1 and 7.");
                        break;
                    case "gameClear":
                        if (!bool.TryParse(attribute.Value.Trim(), out product.RequireGameClear))
                            throw new InvalidDataException("Unlock gameClear must be true or false.");
                        break;
                    default: throw new InvalidDataException("Unknown Unlock attribute: " + attribute.Name);
                }
            }
            foreach (XmlElement condition in unlock.SelectNodes("*"))
            {
                if (condition.Name != "SoldBattlePage")
                    throw new InvalidDataException("Unknown Unlock condition: " + condition.Name);
                product.RequiredSales.Add(Reference(condition, owner, "id"));
            }
        }

        private static void Read(string path, Action<XmlElement> add)
        {
            if (!File.Exists(path)) return;
            try
            {
                using (var reader = XmlReader.Create(path, new XmlReaderSettings {
                    XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 8 * 1024 * 1024
                }))
                {
                    var root = Serde.FromXml<LibraryShopXml>(reader);
                    if (root == null || root.Version != "1") throw new InvalidDataException("Expected <LibraryShop version=\"1\">.");
                    foreach (var entry in root.Entries ?? new XmlElement[0])
                    {
                        try { add(entry); }
                        catch (Exception e) { Debug.LogWarning("[B.E.P LibraryShop] " + path + " [" + entry.GetAttribute("id") + "]: " + e.Message); }
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[B.E.P LibraryShop] " + path + ": " + e.Message); }
        }

        private static XmlElement RequiredText(XmlElement node, string name)
        {
            var text = node[name];
            if (text == null || (string.IsNullOrWhiteSpace(text.GetAttribute("textId")) && string.IsNullOrWhiteSpace(text.InnerText)))
                throw new InvalidDataException("Missing " + name);
            return text;
        }

        private static string Required(XmlElement node, string name)
        {
            var value = node.GetAttribute(name).Trim();
            if (value.Length == 0) throw new InvalidDataException("Missing " + name);
            return value;
        }

        private static int Number(XmlElement node, string name) =>
            int.Parse(Required(node, name), NumberStyles.None, CultureInfo.InvariantCulture);

        private static LorId Reference(XmlElement node, string owner, string field)
        {
            string package = node.HasAttribute("packageId") ? node.GetAttribute("packageId").Trim() : owner;
            return new LorId(package == "@origin" ? "" : package, Number(node, field));
        }
    }
}
