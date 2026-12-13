using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Xml.Serialization;
using BEPKeywordSet;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    // Save the actual rolls, effects and point prices. Reordering or editing the
    // candidate tables must never reroll a page that's already in a collection.
    public sealed class GeneratedGuest
    {
        public bool IsBoss;
        public GeneratedBook Book;
        public List<GeneratedCard> Cards = new List<GeneratedCard>();
        public List<int> Deck = new List<int>();
    }

    // These IDs belong to the base game, separate from the exploration passive pool.
    public enum SpeedSkill { None, Speed = 10001, Speed2 = 10004, Speed3 = 10008 }

    public sealed class GeneratedBook
    {
        [XmlAttribute] public int Id;
        [XmlAttribute] public string Name;
        [XmlAttribute] public Rarity Rarity;
        [XmlAttribute] public int Danger;
        [XmlAttribute] public string Skin;
        [XmlAttribute] public int Hp;
        [XmlAttribute] public int Break;
        [XmlAttribute] public int SpeedMin;
        [XmlAttribute] public int SpeedMax;
        // Older prints already saved their full base count and were all Hybrid.
        [XmlAttribute] public int SpeedDice = 1;
        [XmlAttribute, DefaultValue(SpeedSkill.None)] public SpeedSkill SpeedPassive;
        [XmlAttribute, DefaultValue(EquipRangeType.Hybrid)] public EquipRangeType RangeType = EquipRangeType.Hybrid;
        [XmlAttribute] public int Light;
        [XmlAttribute] public AtkResist Slash;
        [XmlAttribute] public AtkResist Pierce;
        [XmlAttribute] public AtkResist Blunt;
        [XmlAttribute] public AtkResist SlashBreak;
        [XmlAttribute] public AtkResist PierceBreak;
        [XmlAttribute] public AtkResist BluntBreak;
        [XmlElement("Passive")] public List<int> Passives = new List<int>();

        // Only the battle copy gets the guest bonus. The saved page always
        // carries the original rolls. Round to the nearest integer, halves up.
        internal BookXmlInfo ToGuestXml(bool boss = false)
        {
            int tenths = ExplorationGenerator.GuestStatTenths(Danger) * (boss ? 2 : 1);
            var info = ToXml();
            info.EquipEffect.Hp = (Hp * tenths + 5) / 10;
            info.EquipEffect.Break = (Break * tenths + 5) / 10;
            return info;
        }

        public BookXmlInfo ToXml()
        {
            var skills = Passives.ConvertAll(id => new LorId(ExplorationGenerator.PackageId, id));
            if (SpeedPassive != SpeedSkill.None) skills.Add(new LorId((int)SpeedPassive));
            return new BookXmlInfo
            {
                workshopID = ExplorationGenerator.PackageId, _id = Id, InnerName = Name + "のページ",
                CharacterSkin = { Skin }, RandomFace = true, Chapter = Danger, Rarity = Rarity, RangeType = RangeType,
                _bookIcon = Danger == 7 ? "HanaAssociation" : "Chapter" + Danger, speedDiceNumber = SpeedDice,
                EquipEffect = new BookEquipEffect
                {
                    Hp = Hp, Break = Break, SpeedMin = SpeedMin, Speed = SpeedMax,
                    StartPlayPoint = Light, MaxPlayPoint = Light,
                    SResist = Slash, PResist = Pierce, HResist = Blunt,
                    SBResist = SlashBreak, PBResist = PierceBreak, HBResist = BluntBreak,
                    PassiveList = skills,
                    _PassiveList = skills.ConvertAll(id => new LorIdXml(id.IsBasic() ? "@origin" : id.packageId, id.id))
                }
            };
        }
    }

    public sealed class GeneratedCard
    {
        [XmlAttribute] public int Id;
        [XmlAttribute] public string Name;
        [XmlAttribute] public Rarity Rarity;
        [XmlAttribute] public int Danger;
        [XmlAttribute] public string Artwork;
        [XmlAttribute] public CardRange Range = CardRange.Near;
        [XmlAttribute] public int Cost;
        [XmlAttribute] public int Budget;
        public ExplorationEffect Effect;
        [XmlElement("Die")] public GeneratedDie[] Dice;

        internal bool IsMass => Range == CardRange.FarArea || Range == CardRange.FarAreaEach;
        internal int RangePoints => IsMass ? 8 : 0;
        [XmlIgnore] public int Spent => RangePoints + (Effect?.Points ?? 0) +
            Dice.Sum(die => die.Points + (die.Effect?.Points ?? 0));

        public DiceCardXmlInfo ToXml() => new DiceCardXmlInfo
        {
            workshopID = ExplorationGenerator.PackageId, _id = Id, workshopName = Name,
            Artwork = Artwork, Rarity = Rarity, Chapter = Danger,
            Spec = new DiceCardSpec { Cost = Cost, Ranged = Range, affection = IsMass ? CardAffection.Team : CardAffection.One },
            // Incineration belongs to the physical page, not its on-play script.
            Script = Effect?.When == Trigger.Incinerate ? "" : Effect?.Script(true) ?? "",
            ScriptDesc = Effect?.Text ?? "",
            DiceBehaviourList = Dice.Select(die => die.ToXml()).ToList()
        };
    }

    public enum DieTrait { Normal, Counter, Retained, Linked, Guaranteed, Subtractive, Coin, ResonanceCoin }

    [XmlType("Die")]
    public sealed class GeneratedDie
    {
        [XmlAttribute] public BehaviourDetail Detail;
        [XmlAttribute] public DieTrait Trait;
        [XmlAttribute] public int Min;
        [XmlAttribute] public int Max;
        [XmlAttribute] public int CoinPower;
        [XmlAttribute] public int Points;
        [XmlAttribute, DefaultValue(1f)] public float Weight = 1;
        [XmlAttribute, DefaultValue(Rarity.Common)] public Rarity MinRarity = Rarity.Common;
        public ExplorationEffect Effect;

        internal bool Attack => Detail <= BehaviourDetail.Hit;
        internal bool Coin => Trait == DieTrait.Coin || Trait == DieTrait.ResonanceCoin;
        internal GeneratedDie Copy() => (GeneratedDie)MemberwiseClone();

        internal DiceBehaviour ToXml()
        {
            var motion = Detail == BehaviourDetail.Slash ? MotionDetail.H :
                Detail == BehaviourDetail.Penetrate ? MotionDetail.Z :
                Detail == BehaviourDetail.Hit ? MotionDetail.J :
                Detail == BehaviourDetail.Guard ? MotionDetail.G : MotionDetail.E;
            var result = new DiceBehaviour
            {
                Type = Trait == DieTrait.Counter ? BehaviourType.Standby : Attack ? BehaviourType.Atk : BehaviourType.Def,
                Detail = Detail, Min = Min, Dice = Max, MotionDetail = motion,
                EffectRes = motion == MotionDetail.E ? "" : "Basic_" + motion,
                Script = Effect?.Script(false) ?? "", Desc = Effect?.Text ?? ""
            };
            // Match the native ExtraDice markers (including copy propagation).
            switch (Trait)
            {
                case DieTrait.Retained: Retained_Die.Mark(result); break;
                case DieTrait.Linked: Linked_Die.Mark(result); break;
                case DieTrait.Guaranteed: Guaranteed_Die.Mark(result); break;
                case DieTrait.Subtractive: Subtractive_Die.Mark(result); break;
                case DieTrait.Coin:
                case DieTrait.ResonanceCoin: Coin_Die.SetDefinition(result, CoinPower, Trait == DieTrait.ResonanceCoin); break;
            }
            return result;
        }
    }
}
