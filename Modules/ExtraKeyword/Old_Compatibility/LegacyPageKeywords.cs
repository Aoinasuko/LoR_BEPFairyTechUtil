using System;
using System.Xml;

namespace BEPKeywordSet
{
    // Map the original Card children to the same definitions as the new list.
    internal static class LegacyPageKeywords
    {
        internal static void Read(XmlElement card, Action<string, XmlElement> bind, Action<string> warn)
        {
            if (card["GroupCombat"] is XmlElement group) bind("GroupCombat", group);
            var banned = card["Banned"] ?? (card["Keyword"] == null ? null :
                card.SelectSingleNode("Keyword[.='BEPBanned']") as XmlElement);
            if (banned != null) bind("Banned", banned);
            if (card["Evolution"] is XmlElement evolution) bind("Evolution", evolution);
            if (card["Incineration"] is XmlElement burn) bind("Incineration", burn);
            if (card["Recollection"] is XmlElement recollection)
            {
                // The old format required an explicit wait, even for a single scene.
                if (recollection.HasAttribute("Wait")) bind("Reminiscence", recollection);
                else warn("Recollection requires a positive Wait.");
            }
            if (card["Choice"] is XmlElement choice) bind("Choice", choice);
        }
    }
}
