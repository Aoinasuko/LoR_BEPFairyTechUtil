using System;
using System.Xml;

namespace BEPKeywordSet
{
    internal static class LegacyDieAttributes
    {
        internal static bool HasDice(XmlElement list) =>
            list.SelectSingleNode("Behaviour[@Retain='true' or @Linked='true' or @Guaranteed='true' or @Subtract='true' or @Coin or @Void='true']") != null;

        // Old pages described a special die through an attribute instead of a catalog ID.
        internal static string Read(XmlElement node, string source, Action<string> warn, out int? power)
        {
            power = null;
            if (node.GetAttribute("Void") == "true") return "BEPVoid";
            if (node.GetAttribute("Guaranteed") == "true") return "BEPGuaranteed";
            if (node.GetAttribute("Linked") == "true") return "BEPLinked";
            if (node.GetAttribute("Subtract") == "true") return "BEPSubtractive";
            if (node.GetAttribute("Retain") == "true") return "BEPRetained";
            if (!node.HasAttribute("Coin")) return null;
            if (!DieDefinitions.ReadNumber(node, "Coin", out int amount))
            {
                warn(source + ": Coin requires a signed integer.");
                return null;
            }
            power = amount;
            return node.GetAttribute("Resonance") == "true" ? "BEPResonanceCoin" : "BEPCoin";
        }
    }
}
