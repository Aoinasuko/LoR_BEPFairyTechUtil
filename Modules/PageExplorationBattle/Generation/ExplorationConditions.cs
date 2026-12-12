using System;
using System.Collections.Generic;
using BEPKeywordSet;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    public enum EffectCondition
    {
        None, Singleton, LowHand, LargeHand, LowDeck, LowLight, SpareLight,
        FullHealth, LowHealth, LowStagger, HighEmotion, Fast, Slow,
        EarlyScene, LateScene, OddScene, EvenScene, FewAllies, Outnumbered, Debuffed,
        TargetHealthy, TargetWounded, TargetHigherHp, TargetLowStagger, TargetDebuffed,
        TargetBurning, TargetBleeding, TargetPoisoned, TargetSmoke
    }

    internal static class ExplorationConditions
    {
        // A rule that reads the opponent needs a particular victim. Mass attacks
        // supply one on hit, but not when the page is first used.
        private sealed class Rule
        {
            internal readonly string Prefix;
            internal readonly string[] Keywords;
            internal readonly bool NeedsOpponent;
            internal readonly Func<BattlePlayingCardDataInUnitModel, BattleUnitModel, bool> Test;

            internal Rule(string prefix, Func<BattlePlayingCardDataInUnitModel, bool> test, params string[] keywords)
                : this(prefix, (card, _) => test(card), keywords)
            {
                NeedsOpponent = false;
            }

            internal Rule(string prefix, Func<BattlePlayingCardDataInUnitModel, BattleUnitModel, bool> test,
                params string[] keywords)
            {
                Prefix = prefix;
                Keywords = keywords;
                NeedsOpponent = true;
                Test = test;
            }
        }

        private static int Scene => Singleton<StageController>.Instance.RoundTurn;

        private static bool LowStagger(BattleUnitModel unit) =>
            unit.breakDetail != null && unit.breakDetail.breakGauge <= unit.breakDetail.GetDefaultBreakGauge() / 2;

        private static bool Has(BattleUnitModel unit, KeywordBuf status) =>
            unit.bufListDetail?.GetActivatedBuf(status)?.stack > 0;

        private static bool Outnumbered(BattleUnitModel owner)
        {
            var units = BattleObjectManager.instance;
            return units.GetAliveList(owner.faction).Count < units.GetAliveList_opponent(owner.faction).Count;
        }

        private static readonly Dictionary<EffectCondition, Rule> Rules = new Dictionary<EffectCondition, Rule>
        {
            [EffectCondition.None] = new Rule("", _ => true),
            // Use the same check as the base game's Singleton pages, including
            // the in-use and discarded piles and the game's exempt page IDs.
            [EffectCondition.Singleton] = new Rule("「唯一」状態なら、",
                c => c.owner.allyCardDetail?.IsHighlander() == true, "OnlyOne_Keyword"),
            [EffectCondition.LowHand] = new Rule("手元のページが2枚以下なら、",
                c => c.owner.allyCardDetail?.GetHand().Count <= 2),
            [EffectCondition.LargeHand] = new Rule("手元のページが4枚以上なら、",
                c => c.owner.allyCardDetail?.GetHand().Count >= 4),
            [EffectCondition.LowDeck] = new Rule("山札のページが2枚以下なら、",
                c => c.owner.allyCardDetail?.GetDeck().Count <= 2),
            [EffectCondition.LowLight] = new Rule("残りの光が1以下なら、", c => c.owner.PlayPoint <= 1),
            [EffectCondition.SpareLight] = new Rule("残りの光が2以上なら、", c => c.owner.PlayPoint >= 2),
            [EffectCondition.FullHealth] = new Rule("体力が最大値なら、", c => c.owner.hp >= c.owner.MaxHp),
            [EffectCondition.LowHealth] = new Rule("体力が最大値の50%以下なら、", c => c.owner.hp <= c.owner.MaxHp / 2f),
            [EffectCondition.LowStagger] = new Rule("混乱抵抗値が最大値の50%以下なら、", c => LowStagger(c.owner)),
            [EffectCondition.HighEmotion] = new Rule("感情レベルが2以上なら、", c => c.owner.emotionDetail.EmotionLevel >= 2),
            [EffectCondition.Fast] = new Rule("速度が4以上なら、", c => c.speedDiceResultValue >= 4),
            [EffectCondition.Slow] = new Rule("速度が3以下なら、", c => c.speedDiceResultValue <= 3),
            [EffectCondition.EarlyScene] = new Rule("1～2幕目なら、", c => Scene <= 2),
            [EffectCondition.LateScene] = new Rule("3幕目以降なら、", c => Scene >= 3),
            [EffectCondition.OddScene] = new Rule("奇数幕なら、", c => Scene % 2 == 1),
            [EffectCondition.EvenScene] = new Rule("偶数幕なら、", c => Scene % 2 == 0),
            [EffectCondition.FewAllies] = new Rule("生存している味方が自分を含めて2名以下なら、",
                c => BattleObjectManager.instance.GetAliveList(c.owner.faction).Count <= 2),
            [EffectCondition.Outnumbered] = new Rule("生存している味方の数が敵より少なければ、", c => Outnumbered(c.owner)),
            [EffectCondition.Debuffed] = new Rule("自分に状態異常があれば、",
                c => c.owner.bufListDetail?.GetNegativeBufTypeCount() > 0),

            [EffectCondition.TargetHealthy] = new Rule("相手の体力が最大値の75%以上なら、", (_, t) => t.hp >= t.MaxHp * .75f),
            [EffectCondition.TargetWounded] = new Rule("相手の体力が最大値の50%以下なら、", (_, t) => t.hp <= t.MaxHp / 2f),
            [EffectCondition.TargetHigherHp] = new Rule("相手の体力が自分より多ければ、", (c, t) => t.hp > c.owner.hp),
            [EffectCondition.TargetLowStagger] = new Rule("相手の混乱抵抗値が最大値の50%以下なら、", (_, t) => LowStagger(t)),
            [EffectCondition.TargetDebuffed] = new Rule("相手に状態異常があれば、",
                (_, t) => t.bufListDetail?.GetNegativeBufTypeCount() > 0),
            [EffectCondition.TargetBurning] = new Rule("相手に火傷があれば、", (_, t) => Has(t, KeywordBuf.Burn), "Burn_Keyword"),
            [EffectCondition.TargetBleeding] = new Rule("相手に出血があれば、", (_, t) => Has(t, KeywordBuf.Bleeding), "Bleeding_Keyword"),
            [EffectCondition.TargetPoisoned] = new Rule("相手に毒があれば、", (_, t) => Keyword_Utilities.HasPoison(t), "BEPPoison"),
            [EffectCondition.TargetSmoke] = new Rule("相手に煙があれば、", (_, t) => Has(t, KeywordBuf.Smoke), "Smoke_Keyword")
        };

        internal static bool Matches(EffectCondition condition, BattlePlayingCardDataInUnitModel card, BattleUnitModel opponent)
        {
            if (condition == EffectCondition.None) return true;
            return card?.owner != null && Rules.TryGetValue(condition, out var rule) &&
                   (!rule.NeedsOpponent || opponent != null) && rule.Test(card, opponent);
        }

        internal static string Text(EffectCondition condition) => Rules[condition].Prefix;
        internal static string[] Keywords(EffectCondition condition) => Rules[condition].Keywords;
        internal static bool NeedsOpponent(EffectCondition condition) => Rules[condition].NeedsOpponent;
    }
}
