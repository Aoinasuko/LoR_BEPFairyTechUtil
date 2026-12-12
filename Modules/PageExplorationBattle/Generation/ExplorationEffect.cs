using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using BEPKeywordSet;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    public enum Trigger { None, Use, Clash, OneSide, Hit, Win, Lose, Draw, Even, Odd }

    // Native buffs use their game's value. The other operations never pass
    // through the game's keyword enum or its localization tables.
    public enum EffectAction
    {
        None, Burn = KeywordBuf.Burn, Bleeding = KeywordBuf.Bleeding, Paralysis = KeywordBuf.Paralysis,
        Vulnerable = KeywordBuf.Vulnerable, Weak = KeywordBuf.Weak, Disarm = KeywordBuf.Disarm,
        Binding = KeywordBuf.Binding, Smoke = KeywordBuf.Smoke, Fairy = KeywordBuf.Fairy,
        Strength = KeywordBuf.Strength, Endurance = KeywordBuf.Endurance, Quickness = KeywordBuf.Quickness,
        Protection = KeywordBuf.Protection, BreakProtection = KeywordBuf.BreakProtection, DmgUp = KeywordBuf.DmgUp,
        SlashPowerUp = KeywordBuf.SlashPowerUp, PenetratePowerUp = KeywordBuf.PenetratePowerUp,
        HitPowerUp = KeywordBuf.HitPowerUp, AllPowerUp = KeywordBuf.AllPowerUp,
        Poison = 1000, Instant, Heal, RecoverBreak, Draw, Light
    }

    [XmlType("Effect")]
    public sealed class ExplorationEffect
    {
        [XmlAttribute] public Trigger When;
        [XmlAttribute, DefaultValue(EffectAction.None)] public EffectAction Action;
        [XmlAttribute] public int Amount;
        [XmlAttribute] public int Points;
        [XmlAttribute, DefaultValue(Rarity.Common)] public Rarity MinRarity = Rarity.Common;
        [XmlAttribute, DefaultValue(EffectCondition.None)] public EffectCondition Condition;
        [XmlAttribute, DefaultValue(0)] public int Recollection;
        [XmlAttribute, DefaultValue(SpecialAction.None)] public SpecialAction Special;

        internal ExplorationEffect Copy() => (ExplorationEffect)MemberwiseClone();

        internal void Validate(bool page)
        {
            bool shared = When == Trigger.Hit || When == Trigger.Win || When == Trigger.Lose;
            bool pageOnly = When == Trigger.Use || When == Trigger.Clash || When == Trigger.OneSide;
            bool validAction = Special == SpecialAction.None ? Action != EffectAction.None :
                page && Action == EffectAction.None && MinRarity == Rarity.Unique && Condition == EffectCondition.None &&
                Recollection == 0 && ExplorationSpecial.Valid(this);
            if (When == Trigger.None || (!shared && page != pageOnly) ||
                !validAction || Amount < 1 || Amount > 99 || Points < 1 ||
                MinRarity < Rarity.Common || MinRarity > Rarity.Unique || Recollection < 0 || Recollection > 99 ||
                (!page && (Condition != EffectCondition.None || Recollection != 0)))
                throw new InvalidDataException((page ? "PageEffects" : "DiceEffects") +
                    ".xml: invalid effect (" + When + ", " + Action + ", " + Special + ", " + MinRarity + ").");
        }

        internal bool FitsPage(GeneratedCard page, int points) =>
            MinRarity <= page.Rarity && Points <= points && FitsRange(page.Range);

        internal bool Fits(GeneratedDie die)
        {
            if (When == Trigger.Hit && !die.Attack) return false;
            if (die.Trait == DieTrait.Guaranteed && (When == Trigger.Draw || When == Trigger.Lose)) return false;
            if (!die.Coin && die.Min == die.Max && (When == Trigger.Even || When == Trigger.Odd))
                return (die.Min % 2 == 0) == (When == Trigger.Even);
            return true;
        }

        private static bool Mass(CardRange range) => range == CardRange.FarArea || range == CardRange.FarAreaEach;

        // Mass attacks use one roll against many units and have no clash callbacks.
        // Only the hit callback identifies a particular victim, so reserve debuffs
        // for hits and allow self-effects on use or on the roll as well.
        internal bool FitsRange(CardRange range)
        {
            if (Special != SpecialAction.None) return ExplorationSpecial.FitsRange(this, range);
            return !Mass(range) || When == Trigger.Hit ||
                (!Debuff && !ExplorationConditions.NeedsOpponent(Condition) &&
                    (When == Trigger.Use || When == Trigger.Even || When == Trigger.Odd));
        }

        internal string Script(bool page) => ExplorationScripts.Register(this, page);

        internal string Timing
        {
            get
            {
                switch (When)
                {
                    case Trigger.Use: return "[使用時] ";
                    case Trigger.Clash: return "[マッチ開始時] ";
                    case Trigger.OneSide: return "一方攻撃の場合、";
                    case Trigger.Hit: return "[的中] ";
                    case Trigger.Win: return "[マッチ勝利] ";
                    case Trigger.Lose: return "[マッチ敗北] ";
                    case Trigger.Draw: return "マッチで引き分けた場合、";
                    case Trigger.Even: return "元の出目が偶数なら、";
                    case Trigger.Odd: return "元の出目が奇数なら、";
                    default: throw new InvalidDataException("Invalid trigger: " + When);
                }
            }
        }

        private string Status
        {
            get
            {
                switch (Action)
                {
                    case EffectAction.Burn: return "火傷";
                    case EffectAction.Bleeding: return "出血";
                    case EffectAction.Poison: return "毒";
                    case EffectAction.Paralysis: return "麻痺";
                    case EffectAction.Vulnerable: return "脆弱";
                    case EffectAction.Weak: return "虚弱";
                    case EffectAction.Disarm: return "武装解除";
                    case EffectAction.Binding: return "束縛";
                    case EffectAction.Smoke: return "煙";
                    case EffectAction.Fairy: return "妖精";
                    case EffectAction.Strength: return "パワー";
                    case EffectAction.Endurance: return "忍耐";
                    case EffectAction.Quickness: return "クイック";
                    case EffectAction.Protection: return "保護";
                    case EffectAction.BreakProtection: return "混乱保護";
                    case EffectAction.DmgUp: return "ダメージ量増加";
                    case EffectAction.SlashPowerUp: return "斬撃威力増加";
                    case EffectAction.PenetratePowerUp: return "貫通威力増加";
                    case EffectAction.HitPowerUp: return "打撃威力増加";
                    case EffectAction.AllPowerUp: return "威力増加";
                    case EffectAction.Instant: return "瞬発";
                    default: throw new InvalidDataException("Invalid status: " + Action);
                }
            }
        }

        private bool Debuff => Action == EffectAction.Burn || Action == EffectAction.Bleeding ||
            Action == EffectAction.Poison || Action == EffectAction.Paralysis || Action == EffectAction.Vulnerable ||
            Action == EffectAction.Weak || Action == EffectAction.Disarm || Action == EffectAction.Binding ||
            Action == EffectAction.Smoke || Action == EffectAction.Fairy;

        internal string Text => Special != SpecialAction.None ? ExplorationSpecial.Text(this) :
            (Recollection > 0 ? "[追憶 " + Recollection + "]\n" : "") + Timing + ExplorationConditions.Text(Condition) + Description;

        private string Description
        {
            get
            {
                switch (Action)
                {
                    case EffectAction.Draw: return "ページを" + Amount + "枚引く";
                    case EffectAction.Light: return "光を" + Amount + "回復";
                    case EffectAction.Heal: return "体力を" + Amount + "回復";
                    case EffectAction.RecoverBreak: return "混乱抵抗値を" + Amount + "回復";
                    default:
                        var next = Action != EffectAction.Burn && Action != EffectAction.Poison;
                        return (next ? "次の幕に" : "") + Status + "を" + Amount + (Debuff ? "付与" : "得る");
                }
            }
        }

        internal string[] Keywords
        {
            get
            {
                if (Special != SpecialAction.None) return ExplorationSpecial.Keywords(this);
                var words = ActionKeywords;
                if (Condition != EffectCondition.None) words = words.Union(ExplorationConditions.Keywords(Condition)).ToArray();
                if (Recollection > 0) words = words.Concat(new[] { "BEPReturnCard" }).ToArray();
                return words;
            }
        }

        private string[] ActionKeywords
        {
            get
            {
                switch (Action)
                {
                    case EffectAction.Poison: return new[] { "BEPPoison" };
                    case EffectAction.Instant: return new[] { "BEPInstant" };
                    case EffectAction.Draw: case EffectAction.Light: case EffectAction.Heal: case EffectAction.RecoverBreak:
                        return Array.Empty<string>();
                    case EffectAction.DmgUp: case EffectAction.SlashPowerUp: case EffectAction.PenetratePowerUp:
                    case EffectAction.HitPowerUp: case EffectAction.AllPowerUp:
                        return new[] { Action.ToString() };
                    default: return new[] { Action + "_Keyword" };
                }
            }
        }

        internal bool Matches(Trigger trigger, BattlePlayingCardDataInUnitModel card, BattleUnitModel areaVictim)
        {
            if (trigger != When || card?.owner == null) return false;
            // GiveDamage also invokes the ordinary page hit callback immediately
            // after OnSucceedAreaAttack. Count each connected hit exactly once.
            if (trigger == Trigger.Hit && areaVictim == null && Mass(card.card?.GetSpec()?.Ranged ?? CardRange.Near))
                return false;
            return Condition == EffectCondition.None || ExplorationConditions.Matches(Condition, card, areaVictim ?? card.target);
        }

        internal void Apply(Trigger trigger, BattlePlayingCardDataInUnitModel card, BattleUnitModel areaVictim = null)
        {
            if (!Matches(trigger, card, areaVictim)) return;
            BattleUnitModel owner = card.owner;
            BattleUnitModel opponent = areaVictim ?? card.target;
            switch (Action)
            {
                case EffectAction.Draw: owner.allyCardDetail.DrawCards(Amount); break;
                case EffectAction.Light: owner.cardSlotDetail.RecoverPlayPoint(Amount); break;
                case EffectAction.Heal: owner.RecoverHP(Amount); break;
                case EffectAction.RecoverBreak: owner.breakDetail.RecoverBreak(Amount); break;
                case EffectAction.Poison: Keyword_Utilities.AddPoison(opponent, Amount); break;
                case EffectAction.Instant: Keyword_Utilities.AddInstantNextScene(owner, Amount); break;
                default:
                    var target = Debuff ? opponent : owner;
                    target?.bufListDetail.AddKeywordBufByCard((KeywordBuf)Action, Amount, owner);
                    break;
            }
        }
    }
}
