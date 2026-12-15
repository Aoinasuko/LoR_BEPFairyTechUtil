using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPKeywordSet
{
    internal enum DieAnimation { None, Retained, Subtractive, Sparkles, Fade, Coin }

    internal sealed class DieStyle
    {
        internal readonly Color Face, Glow, IconColor, CoinDark, CoinTails;
        internal readonly DieAnimation Animation;

        internal DieStyle(XmlElement node)
        {
            var animation = node.GetAttribute("Animation").Trim();
            if (animation.Length != 0 && (!Enum.IsDefined(typeof(DieAnimation), animation) ||
                !Enum.TryParse(animation, out Animation)))
                throw new FormatException("Unknown Animation " + animation);
            Face = ReadColor(node, "Color", Color.white);
            Glow = ReadColor(node, "Glow", Face);
            IconColor = ReadColor(node, "IconColor", Animation == DieAnimation.Coin ? Color.white : Face);
            CoinDark = ReadColor(node, "CoinDark", Color.Lerp(Glow, Color.black, .5f));
            CoinTails = ReadColor(node, "CoinTails", Color.Lerp(Face, Color.black, .35f));
        }

        private static Color ReadColor(XmlElement node, string name, Color fallback)
        {
            if (!node.HasAttribute(name)) return fallback;
            var text = node.GetAttribute(name).Trim();
            if (text.Length != 7 || text[0] != '#' ||
                !uint.TryParse(text.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb))
                throw new FormatException(name + " must be #RRGGBB.");
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }
    }

    internal sealed class DieDefinition
    {
        internal readonly string Id;
        internal readonly DieStyle Style;
        internal readonly BEPExtraDice_Base Effect;
        internal readonly string[] Keywords;
        internal readonly int Power;
        private readonly HashSet<BehaviourType> types;

        internal DieDefinition(string id, XmlElement node, BEPExtraDice_Base effect)
        {
            Id = id;
            Effect = effect;
            Style = new DieStyle(node);
            if (node.HasAttribute("Power") && !DieDefinitions.ReadNumber(node, "Power", out Power))
                throw new FormatException("Power requires a signed integer.");
            Keywords = node.GetAttribute("Keywords").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
            string type = node.GetAttribute("Type").Trim();
            if (type == "" || type == "Any") return;
            types = new HashSet<BehaviourType>();
            foreach (var part in type.Split(','))
            {
                switch (part.Trim())
                {
                    case "Atk": types.Add(BehaviourType.Atk); break;
                    case "Def": types.Add(BehaviourType.Def); break;
                    case "Standby": types.Add(BehaviourType.Standby); break;
                    default: throw new FormatException("Unknown Type " + part);
                }
            }
        }

        internal bool Accepts(DiceBehaviour die) => die != null && (types == null || types.Contains(die.Type));
    }

    internal sealed class DieCatalog
    {
        private readonly ModDefinitionCatalog<DieDefinition, BEPExtraDice_Base> catalog;

        internal DieCatalog(Action<string> warn)
        {
            catalog = new ModDefinitionCatalog<DieDefinition, BEPExtraDice_Base>(
                "BEPFTU.ExtraDice", "ExtraDice", "Die", "BEPExtraDice_", warn,
                (id, node, effect) => new DieDefinition(id, node, effect));
        }

        internal DieDefinition Find(string id) => catalog.Find(id);
        internal void Load(string directory) => catalog.Load(directory);
        internal void LoadActiveMods() => catalog.LoadActiveMods();
    }
}
