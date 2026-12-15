using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using UnityEngine;

namespace BEPKeywordSet
{
    internal sealed class KeywordCatalog
    {
        private readonly ModDefinitionCatalog<KeywordDefinition, BEPExtraKeyword_Base> definitions;
        internal readonly Action<string> Warn;

        internal KeywordCatalog(Action<string> warn)
        {
            Warn = warn;
            definitions = new ModDefinitionCatalog<KeywordDefinition, BEPExtraKeyword_Base>(
                "BEPFTU.ExtraKeyword", "ExtraKeywords", "Keyword", "BEPExtraKeyword_", warn,
                (id, node, effect) => new KeywordDefinition(id, node, effect));
        }

        internal KeywordDefinition Find(string id) => definitions.Find(id);
        internal void Load(string directory) => definitions.Load(directory);
        internal void LoadActiveMods() => definitions.LoadActiveMods();
    }

    internal sealed class KeywordDefinition
    {
        internal readonly string Id, Tooltip, TooltipA, TooltipShift;
        internal readonly BEPExtraKeyword_Base Effect;
        private readonly Dictionary<string, string> defaults = new Dictionary<string, string>(StringComparer.Ordinal);

        internal KeywordDefinition(string id, XmlElement node, BEPExtraKeyword_Base effect)
        {
            Id = id;
            Effect = effect;
            Tooltip = node.GetAttribute("Tooltip").Trim();
            TooltipA = node.GetAttribute("TooltipA").Trim();
            TooltipShift = node.GetAttribute("TooltipShift").Trim();
            if (effect == null && Tooltip.Length == 0) throw new FormatException("Expected Effect or Tooltip.");
            foreach (XmlAttribute attribute in node.Attributes)
            {
                switch (attribute.Name)
                {
                    case "Id": case "Effect": case "Tooltip": case "TooltipA": case "TooltipShift": continue;
                    default: defaults.Add(attribute.Name, attribute.Value.Trim()); break;
                }
            }
        }

        internal string Default(string name) => defaults.TryGetValue(name, out var value) ? value : null;
    }

    // Keep only this entry's arguments. Retaining the XML node would keep the entire mod's CardInfo alive.
    internal sealed class KeywordBinding
    {
        internal readonly KeywordDefinition Definition;
        internal readonly KeyCode? Key;
        private readonly Dictionary<string, string> arguments = new Dictionary<string, string>(StringComparer.Ordinal);

        internal KeywordBinding(KeywordDefinition definition, XmlElement entry)
        {
            Definition = definition;
            foreach (XmlAttribute attribute in entry.Attributes)
                arguments.Add(attribute.Name, attribute.Value.Trim());
            foreach (XmlNode child in entry.ChildNodes)
            {
                if (!(child is XmlElement argument)) continue;
                if (arguments.ContainsKey(argument.Name)) throw new FormatException("Duplicate argument " + argument.Name);
                arguments.Add(argument.Name, argument.InnerText.Trim());
            }
            if (definition.Effect is BEPExtraKeyword_Choice || definition.Effect is BEPExtraKeyword_Incineration)
            {
                switch (Argument("Key"))
                {
                    case null: break;
                    case "Tab": Key = KeyCode.Tab; break;
                    case "A": Key = KeyCode.A; break;
                    case "Shift": Key = KeyCode.LeftShift; break;
                    default: throw new FormatException("Key must be Tab, Shift or A.");
                }
            }
        }

        internal string Tooltip => Key == KeyCode.A && Definition.TooltipA.Length > 0 ? Definition.TooltipA :
            Key == KeyCode.LeftShift && Definition.TooltipShift.Length > 0 ? Definition.TooltipShift : Definition.Tooltip;

        internal string Argument(string name) => arguments.TryGetValue(name, out var value) ? value : Definition.Default(name);

        internal int Number(string name, int minimum)
        {
            if (!int.TryParse(Argument(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value < minimum)
                throw new FormatException(name + " must be an integer >= " + minimum + ".");
            return value;
        }

        internal LorId Target(LorId source)
        {
            var target = LorId.MakeLorId(new LorIdXml(Argument("Pid") ?? "", Number("ID", 0)), source.packageId);
            if (target == source) throw new FormatException("Target points to the same page.");
            return target;
        }
    }
}
