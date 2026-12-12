using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using BEPKeywordSet;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    public enum Trigger { None, Use, Clash, OneSide, Hit, Win, Lose, Draw, Even, Odd, Start, Incinerate }

    // Native buffs use the game's IDs. Never persist runtime IDs assigned by Hermes.
    public enum EffectAction
    {
        None, Burn = KeywordBuf.Burn, Bleeding = KeywordBuf.Bleeding, Paralysis = KeywordBuf.Paralysis,
        Vulnerable = KeywordBuf.Vulnerable, Weak = KeywordBuf.Weak, Disarm = KeywordBuf.Disarm,
        Binding = KeywordBuf.Binding, Smoke = KeywordBuf.Smoke, Fairy = KeywordBuf.Fairy,
        Strength = KeywordBuf.Strength, Endurance = KeywordBuf.Endurance, Quickness = KeywordBuf.Quickness,
        Protection = KeywordBuf.Protection, BreakProtection = KeywordBuf.BreakProtection, DmgUp = KeywordBuf.DmgUp,
        SlashPowerUp = KeywordBuf.SlashPowerUp, PenetratePowerUp = KeywordBuf.PenetratePowerUp,
        HitPowerUp = KeywordBuf.HitPowerUp, AllPowerUp = KeywordBuf.AllPowerUp,
        Poison = 1000, Instant, Heal, RecoverBreak, Draw, Light, Shield, ClashPowerUp
    }

    [XmlType("Effect")]
    public sealed class ExplorationEffect
    {
        [XmlAttribute] public Trigger When;
        [XmlAttribute, DefaultValue(EffectAction.None)] public EffectAction Action;
        [XmlAttribute] public int Amount;
        [XmlAttribute, DefaultValue(EffectAction.None)] public EffectAction Then;
        [XmlAttribute, DefaultValue(0)] public int ThenAmount;
        [XmlAttribute, DefaultValue(-1)] public int Incineration = -1;
        [XmlAttribute, DefaultValue(false)] public bool All;
        [XmlAttribute] public int Points;
        [XmlAttribute, DefaultValue(1f)] public float Weight = 1;
        [XmlAttribute, DefaultValue(Rarity.Common)] public Rarity MinRarity = Rarity.Common;
        [XmlAttribute, DefaultValue(EffectCondition.None)] public EffectCondition Condition;
        [XmlAttribute, DefaultValue(0)] public int Recollection;
        [XmlAttribute, DefaultValue(SpecialAction.None)] public SpecialAction Special;

        internal ExplorationEffect Copy() => (ExplorationEffect)MemberwiseClone();

        internal void Validate(bool page)
        {
            bool shared = When == Trigger.Hit || When == Trigger.Win || When == Trigger.Lose;
            bool pageOnly = When == Trigger.Use || When == Trigger.Clash || When == Trigger.OneSide ||
                When == Trigger.Start || When == Trigger.Incinerate;
            bool validPair = Then == EffectAction.None ? ThenAmount == 0 :
                page && Special == SpecialAction.None && Then != Action && ThenAmount >= 1 && ThenAmount <= 99;
            // A manual burn has no opponent and is never put into play.
            bool validBurn = When != Trigger.Incinerate ? Incineration == -1 && !All :
                Incineration >= 0 && Incineration <= 99 && (All || !Debuff(Action)) && Then == EffectAction.None &&
                Condition == EffectCondition.None && Recollection == 0 && Special == SpecialAction.None;
            bool validAction = Special == SpecialAction.None ? Action != EffectAction.None :
                page && Action == EffectAction.None && MinRarity == Rarity.Unique && Condition == EffectCondition.None &&
                Recollection == 0 && ExplorationSpecial.Valid(this);
            if (When == Trigger.None || (!shared && page != pageOnly) ||
                !validAction || !validPair || !validBurn || Amount < 1 || Amount > 99 || Points < 1 ||
                !ExplorationGenerator.ValidWeight(Weight) ||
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
            return !Mass(range) || When == Trigger.Hit || When == Trigger.Incinerate ||
                (!Debuff(Action) && !Debuff(Then) && !ExplorationConditions.NeedsOpponent(Condition) &&
                    (When == Trigger.Use || When == Trigger.Start ||
                     When == Trigger.Even || When == Trigger.Odd));
        }

        internal string Script(bool page) => ExplorationScripts.Register(this, page);

        internal string Timing
        {
            get
            {
                switch (When)
                {
                    case Trigger.Start: return "[戦闘開始] ";
                    case Trigger.Incinerate: return "[焼却 " + Incineration + "] ";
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

        private static string Status(EffectAction action)
        {
            switch (action)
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
                case EffectAction.Shield: return "シールド";
                case EffectAction.ClashPowerUp: return "マッチ威力増加";
                default: throw new InvalidDataException("Invalid status: " + action);
            }
        }

        private static bool Debuff(EffectAction action) => action == EffectAction.Burn || action == EffectAction.Bleeding ||
            action == EffectAction.Poison || action == EffectAction.Paralysis || action == EffectAction.Vulnerable ||
            action == EffectAction.Weak || action == EffectAction.Disarm || action == EffectAction.Binding ||
            action == EffectAction.Smoke || action == EffectAction.Fairy;

        private static bool Resource(EffectAction action) => action == EffectAction.Draw || action == EffectAction.Light ||
            action == EffectAction.Heal || action == EffectAction.RecoverBreak;

        private bool NextScene(EffectAction action)
        {
            if (action == EffectAction.Instant || action == EffectAction.ClashPowerUp) return true;
            return When != Trigger.Start && !Resource(action) && action != EffectAction.Burn &&
                action != EffectAction.Poison && action != EffectAction.Shield;
        }

        internal string Text => Special != SpecialAction.None ? ExplorationSpecial.Text(this) :
            (Recollection > 0 ? "[追憶 " + Recollection + "]\n" : "") + Timing + ExplorationConditions.Text(Condition) + Description;

        private string Description
        {
            get
            {
                if (All && Debuff(Action))
                    return (NextScene(Action) ? "次の幕に" : "") + "敵全員に" + Status(Action) + "を" + Amount + "付与";
                if (Then == EffectAction.None) return (All ? "味方全員が" : "") + Describe(Action, Amount, false);
                if (!Resource(Action) && !Resource(Then) && Debuff(Action) == Debuff(Then) &&
                    NextScene(Action) == NextScene(Then))
                {
                    string first = Status(Action) + (Amount == ThenAmount ? "" : Amount.ToString());
                    return (NextScene(Action) ? "次の幕に" : "") + first + "と" + Status(Then) + "を" +
                        ThenAmount + (Debuff(Action) ? "付与" : "獲得");
                }
                return Describe(Action, Amount, true) + "、" +
                    (NextScene(Action) && !NextScene(Then) ? "即座に" : "") + Describe(Then, ThenAmount, false);
            }
        }

        private string Describe(EffectAction action, int amount, bool continuing)
        {
            switch (action)
            {
                case EffectAction.Draw: return "ページを" + amount + (continuing ? "枚引き" : "枚引く");
                case EffectAction.Light: return "光を" + amount + (continuing ? "回復し" : "回復");
                case EffectAction.Heal: return "体力を" + amount + (continuing ? "回復し" : "回復");
                case EffectAction.RecoverBreak: return "混乱抵抗値を" + amount + (continuing ? "回復し" : "回復");
                default:
                    string verb = Debuff(action) ? (continuing ? "付与し" : "付与") : (continuing ? "得て" : "得る");
                    return (NextScene(action) ? "次の幕に" : "") + Status(action) + "を" + amount + verb;
            }
        }

        internal string[] Keywords
        {
            get
            {
                if (Special != SpecialAction.None) return ExplorationSpecial.Keywords(this);
                var words = ActionKeywords(Action);
                if (Then != EffectAction.None) words = words.Union(ActionKeywords(Then)).ToArray();
                if (Condition != EffectCondition.None) words = words.Union(ExplorationConditions.Keywords(Condition)).ToArray();
                if (Recollection > 0) words = words.Concat(new[] { "BEPReturnCard" }).ToArray();
                if (When == Trigger.Incinerate) words = words.Concat(new[] { "BEPIncineration" }).ToArray();
                return words;
            }
        }

        private static string[] ActionKeywords(EffectAction action)
        {
            switch (action)
            {
                case EffectAction.Poison: return new[] { "BEPPoison" };
                case EffectAction.Instant: return new[] { "BEPInstant" };
                case EffectAction.ClashPowerUp: return new[] { "LimbufOfHermes_ClashPowerUp" };
                // Hermes does not expose an EffectText keyword for Barrier.
                case EffectAction.Shield:
                case EffectAction.Draw: case EffectAction.Light: case EffectAction.Heal: case EffectAction.RecoverBreak:
                    return Array.Empty<string>();
                case EffectAction.DmgUp: case EffectAction.SlashPowerUp: case EffectAction.PenetratePowerUp:
                case EffectAction.HitPowerUp: case EffectAction.AllPowerUp:
                    return new[] { action.ToString() };
                default: return new[] { action + "_Keyword" };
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
            var opponent = areaVictim ?? card.target;
            ApplyAction(Action, Amount, card.owner, Debuff(Action) ? opponent : card.owner);
            if (Then != EffectAction.None) ApplyAction(Then, ThenAmount, card.owner, Debuff(Then) ? opponent : card.owner);
        }

        internal void Incinerate(BattleUnitModel owner)
        {
            if (!All)
            {
                ApplyAction(Action, Amount, owner, owner);
                return;
            }
            var units = BattleObjectManager.instance;
            var targets = Debuff(Action) ? units.GetAliveList_opponent(owner.faction) : units.GetAliveList(owner.faction);
            foreach (var target in targets) ApplyAction(Action, Amount, owner, target);
        }

        private void ApplyAction(EffectAction action, int amount, BattleUnitModel owner, BattleUnitModel target)
        {
            if (target == null) return;
            switch (action)
            {
                case EffectAction.Draw: target.allyCardDetail.DrawCards(amount); break;
                case EffectAction.Light: target.cardSlotDetail.RecoverPlayPoint(amount); break;
                case EffectAction.Heal: target.RecoverHP(amount); break;
                case EffectAction.RecoverBreak: target.breakDetail.RecoverBreak(amount); break;
                case EffectAction.Poison: Keyword_Utilities.AddPoison(target, amount); break;
                case EffectAction.Instant: Keyword_Utilities.AddInstantNextScene(target, amount); break;
                case EffectAction.Shield: ExplorationHermes.AddShield(target, amount, owner); break;
                case EffectAction.ClashPowerUp: ExplorationHermes.AddClashPowerUp(target, amount, owner); break;
                default:
                    if (NextScene(action)) target.bufListDetail.AddKeywordBufByCard((KeywordBuf)action, amount, owner);
                    else target.bufListDetail.AddKeywordBufThisRoundByCard((KeywordBuf)action, amount, owner);
                    break;
            }
        }
    }
}
