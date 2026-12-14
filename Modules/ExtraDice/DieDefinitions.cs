using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using LOR_DiceSystem;
using Mod;

namespace BEPKeywordSet
{
    internal static class DieDefinitions
    {
        private static readonly Dictionary<LorId, int> BasePowers = new Dictionary<LorId, int>();
        internal static bool TryGetBasePower(LorId id, out int value)
        {
            value = 0;
            return id != null && BasePowers.TryGetValue(id, out value);
        }

        internal static void Reload()
        {
            BasePowers.Clear();
            Retained_Die.ClearDefinitions();
            Linked_Die.ClearDefinitions();
            Guaranteed_Die.ClearDefinitions();
            Subtractive_Die.ClearDefinitions();
            Coin_Die.ClearDefinitions();
            Void_Die.ClearDefinitions();
            CardXml.ReadAll(ReadPage);
        }

        internal static void ReadPage(XmlElement card, LorId id)
        {
            if (card["BasePower"] is XmlElement power && ReadNumber(power, "Value", out int value))
                BasePowers[id] = value;
            ReadDieDefinitions(card, id);
        }

        private static bool ReadNumber(XmlElement node, string attribute, out int number) =>
            int.TryParse(node.GetAttribute(attribute), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);

        private static void Warn(string message) => Singleton<ModContentManager>.Instance.AddWarningLog("[B.E.P Fairy Tech Util] " + message);
        private static void ReadDieDefinitions(XmlElement card, LorId id)
        {
            var list = card["BehaviourList"];
            if (list?.SelectSingleNode("Behaviour[@Retain='true' or @Linked='true' or @Guaranteed='true' or @Subtract='true' or @Coin or @Void='true']") == null) return;
            var dice = ItemXmlDataList.instance.GetCardItem(id, errNull: true)?.DiceBehaviourList;
            if (dice == null) return;
            int index = 0;
            foreach (XmlElement element in list.SelectNodes("Behaviour"))
            {
                if (index >= dice.Count) break;
                var die = dice[index++];
                if (element.GetAttribute("Void") == "true")
                {
                    Void_Die.Mark(die);
                    continue;
                }
                if (element.GetAttribute("Guaranteed") == "true")
                    Guaranteed_Die.Mark(die);
                if (element.GetAttribute("Linked") == "true")
                    Linked_Die.Mark(die);
                if (element.GetAttribute("Retain") == "true" &&
                    (die.Type == BehaviourType.Atk || die.Type == BehaviourType.Def))
                    Retained_Die.Mark(die);
                if (element.GetAttribute("Subtract") == "true" && die.Type == BehaviourType.Atk)
                    Subtractive_Die.Mark(die);
                if (element.HasAttribute("Coin"))
                {
                    if (ReadNumber(element, "Coin", out int power))
                        Coin_Die.SetDefinition(die, power, element.GetAttribute("Resonance") == "true");
                    else Warn(id + ", die " + index + ": Coin requires a signed integer.");
                }
            }
        }

    }
}
