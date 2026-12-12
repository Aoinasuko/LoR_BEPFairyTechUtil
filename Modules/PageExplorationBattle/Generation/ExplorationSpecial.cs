using System;
using System.Collections.Generic;
using System.Linq;
using BEPKeywordSet;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    public enum SpecialAction
    {
        None,
        DestroyFirst, DestroyHighest, DestroyAttacks, DestroyRest, Reuse,
        Counterblow, Rearguard, Mirror, Sunder, FairFight,
        Outpace, Ambush, Underdog, Opening, Crescendo,
        Revenge, LastStand, Conserve, Momentum, Equalizer,
        Leech, Drain, ResidualFlame, Rupture, ToxicMist,
        Ignition, Splinter, Frailty, Seal, Hex,
        Cycle, Gambit, HandRefill, Insight, Recharge,
        Overdrive, Balance, Resolve, Baptism, Berserk,
        Rally, Bulwark, Rescue, Supply, Inspiration,
        Evasion, Binding, Unravel, Refuge, BattleOrder
    }

    internal static class ExplorationSpecial
    {
        // Each entry owns both the displayed rule and its callback. PageAbility
        // handles the once-per-play limit separately for each fused source.
        private sealed class Rule
        {
            internal readonly Trigger When;
            internal readonly string Text;
            internal readonly Action<Play> Run;
            internal readonly string[] Keywords;
            internal bool FixedAmount;

            internal Rule(Trigger when, string text, Action<Play> run, params string[] keywords)
            {
                When = when;
                Text = text;
                Run = run;
                Keywords = keywords;
            }
        }

        private static readonly Dictionary<SpecialAction, Rule> Rules = new Dictionary<SpecialAction, Rule>
        {
            [SpecialAction.DestroyFirst] = new Rule(Trigger.Clash, "相手の最初のダイスを破壊する",
                p => p.OpposingCard.DestroyDice(DiceMatch.NextDice)) { FixedAmount = true },
            [SpecialAction.DestroyHighest] = new Rule(Trigger.Clash, "相手の最大値が最も大きいダイスを1個破壊する",
                p => p.OpposingCard.DestroyDice(DiceMatch.MostDiceFace)) { FixedAmount = true },
            [SpecialAction.DestroyAttacks] = new Rule(Trigger.Win, "相手の残りの攻撃ダイスを前から{0}個破壊する",
                p => p.OpposingCard?.DestroyDice(d => DiceMatch.AllAttackDice(d) && d.matchCount < p.Amount, DiceUITiming.AttackAfter)),
            [SpecialAction.DestroyRest] = new Rule(Trigger.Win, "相手の残りのダイスを全て破壊する",
                p => p.OpposingCard?.DestroyDice(DiceMatch.AllDice, DiceUITiming.AttackAfter)) { FixedAmount = true },
            [SpecialAction.Reuse] = new Rule(Trigger.Hit, "この攻撃ダイスを再使用する", p =>
            {
                var die = p.Card.currentBehavior;
                if (die != null && !die.DiceDestroyed && !die.forbiddenBonusDice && die.Type == BehaviourType.Atk)
                    die.isBonusAttack = true;
            }) { FixedAmount = true },
            [SpecialAction.Counterblow] = new Rule(Trigger.Lose, "このページの最後に打撃ダイス(1～{0})を追加する",
                p => p.Append(BehaviourDetail.Hit, p.Amount)),
            [SpecialAction.Rearguard] = new Rule(Trigger.Use, "このページの最後に防御ダイス(1～{0})を追加する",
                p => p.Append(BehaviourDetail.Guard, p.Amount)),
            [SpecialAction.Mirror] = new Rule(Trigger.Clash, "相手のダイスのうち最も大きな最大値をXとし、このページの最後に斬撃ダイス(1～X)を追加する。Xは最大{0}", p =>
            {
                int max = p.OpposingCard.cardBehaviorQueue.Where(d => !d.DiceDestroyed)
                    .Select(d => d.GetDiceMax()).DefaultIfEmpty().Max();
                if (max > 0) p.Append(BehaviourDetail.Slash, Math.Min(p.Amount, max));
            }),
            [SpecialAction.Sunder] = new Rule(Trigger.Clash, "相手のページの全ダイスの威力 -{0}",
                p => p.OpposingCard.ApplyDiceStatBonus(DiceMatch.AllDice, new DiceStatBonus { power = -p.Amount })),
            [SpecialAction.FairFight] = new Rule(Trigger.Clash, "お互いのページの全ダイスが威力の影響を受けない", p =>
            {
                p.Card.ignorePower = true;
                p.OpposingCard.ignorePower = true;
            }) { FixedAmount = true },

            [SpecialAction.Outpace] = new Rule(Trigger.Clash, "自分の速度が相手より大きければ、その差だけこのページの全ダイスの威力増加(最大{0})",
                p => p.Power(Math.Min(p.Amount, Math.Max(0, p.Card.speedDiceResultValue - p.OpposingCard.speedDiceResultValue)))),
            [SpecialAction.Ambush] = new Rule(Trigger.OneSide, "このページで与えるダメージ量と混乱ダメージ量 +{0}",
                p => p.Card.ApplyDiceStatBonus(DiceMatch.AllAttackDice, new DiceStatBonus { dmg = p.Amount, breakDmg = p.Amount })),
            [SpecialAction.Underdog] = new Rule(Trigger.Clash, "このページのダイスの数が相手より少なければ全ダイスの威力 +{0}。そうでなければ光を1回復", p =>
            {
                if (p.Card.GetRemainingAbilityCount() < p.OpposingCard.GetRemainingAbilityCount()) p.Power(p.Amount);
                else p.Owner.cardSlotDetail.RecoverPlayPoint(1);
            }, "Energy_Keyword"),
            [SpecialAction.Opening] = new Rule(Trigger.Use, "このページの最初の攻撃ダイスの最小値と最大値 +{0}",
                p => p.Card.ApplyDiceStatBonus(DiceMatch.NextAttackDice, new DiceStatBonus { min = p.Amount, max = p.Amount })),
            [SpecialAction.Crescendo] = new Rule(Trigger.Use, "このページのダイス1個につき、最後のダイスの威力 +{0}",
                p => p.Card.ApplyDiceStatBonus(DiceMatch.LastDice, new DiceStatBonus { power = p.Amount * p.Card.GetRemainingAbilityCount() })),
            [SpecialAction.Revenge] = new Rule(Trigger.Lose, "このページの残りのダイスの威力 +{0}。残りのダイスがなければ混乱抵抗値を{0}回復", p =>
            {
                if (p.Card.GetRemainingAbilityCount() > 0) p.Power(p.Amount);
                else p.Owner.breakDetail.RecoverBreak(p.Amount);
            }),
            [SpecialAction.LastStand] = new Rule(Trigger.Use, "体力が最大値の50%以下ならこのページの全ダイスの威力 +{0}。そうでなければ体力を{0}回復", p =>
            {
                if (p.Owner.hp <= p.Owner.MaxHp * .5f) p.Power(p.Amount);
                else p.Owner.RecoverHP(p.Amount);
            }, "Recover_Keyword"),
            [SpecialAction.Conserve] = new Rule(Trigger.Use, "光が残っていれば光を1消費し、このページの全ダイスの威力 +{0}。光がなければ光を{0}回復", p =>
            {
                if (p.Owner.PlayPoint == 0) p.Owner.cardSlotDetail.RecoverPlayPoint(p.Amount);
                else
                {
                    p.Owner.cardSlotDetail.LosePlayPoint(1);
                    p.Power(p.Amount);
                }
            }, "Energy_Keyword"),
            [SpecialAction.Momentum] = new Rule(Trigger.Use, "自分の感情レベル+1だけ、このページで与える混乱ダメージ量増加(最大{0})",
                p => p.Card.ApplyDiceStatBonus(DiceMatch.AllAttackDice,
                    new DiceStatBonus { breakDmg = Math.Min(p.Amount, 1 + p.Owner.emotionDetail.EmotionLevel) })),
            [SpecialAction.Equalizer] = new Rule(Trigger.Clash, "相手のページの元のコストがこのページより高ければ、相手の最初のダイスの威力 -{0}。そうでなければページを1枚引く", p =>
            {
                if (p.OpposingCard.card != null && p.Card.card != null && p.OpposingCard.card.GetOriginCost() > p.Card.card.GetOriginCost())
                    p.OpposingCard.ApplyDiceStatBonus(DiceMatch.NextDice, new DiceStatBonus { power = -p.Amount });
                else p.Owner.allyCardDetail.DrawCards(1);
            }, "DrawCard_Keyword"),

            [SpecialAction.Leech] = new Rule(Trigger.Hit, "このダイスで与えたダメージ量だけ体力を回復(最大{0})", p =>
            {
                // RecoverHP(0) heals one point in the native implementation.
                int damage = p.Card.currentBehavior?.DiceResultDamage ?? 0;
                if (damage > 0) p.Owner.RecoverHP(Math.Min(p.Amount, damage));
            }, "Recover_Keyword"),
            [SpecialAction.Drain] = new Rule(Trigger.Hit, "相手の光を最大{0}減少させ、減少させた分だけ光を回復", p =>
            {
                int before = p.Target.PlayPoint;
                int after = p.Target.cardSlotDetail.LosePlayPoint(p.Amount);
                if (before > after) p.Owner.cardSlotDetail.RecoverPlayPoint(before - after);
            }, "Energy_Keyword"),
            [SpecialAction.ResidualFlame] = new Rule(Trigger.Hit, "火傷を{0}付与し、相手の火傷の数だけ混乱ダメージを与える(最大10)", p =>
            {
                p.Now(p.Target, KeywordBuf.Burn, p.Amount);
                int burn = p.Target.bufListDetail.GetActivatedBuf(KeywordBuf.Burn)?.stack ?? 0;
                if (burn > 0 && !p.Target.IsDead())
                    p.Target.TakeBreakDamage(Math.Min(10, burn), DamageType.Card_Ability, p.Owner);
            }, "Burn_Keyword"),
            [SpecialAction.Rupture] = new Rule(Trigger.Hit, "この幕と次の幕に出血を{0}付与", p =>
            {
                p.Now(p.Target, KeywordBuf.Bleeding, p.Amount);
                p.Next(p.Target, KeywordBuf.Bleeding, p.Amount);
            }, "Bleeding_Keyword"),
            [SpecialAction.ToxicMist] = new Rule(Trigger.Hit, "毒と煙を{0}ずつ付与", p =>
            {
                Keyword_Utilities.AddPoison(p.Target, p.Amount);
                p.Now(p.Target, KeywordBuf.Smoke, p.Amount);
            }, "BEPPoison", "Smoke_Keyword"),
            [SpecialAction.Ignition] = new Rule(Trigger.Use, "敵全員に火傷を{0}付与", p =>
            {
                foreach (var enemy in p.Enemies) p.Now(enemy, KeywordBuf.Burn, p.Amount);
            }, "Burn_Keyword"),
            [SpecialAction.Splinter] = new Rule(Trigger.Hit, "相手以外の敵全員に混乱ダメージを{0}与える。他に敵がいなければ相手に与える", p =>
            {
                var others = p.Enemies.Where(unit => unit != p.Target).ToList();
                if (others.Count == 0) others.Add(p.Target);
                foreach (var unit in others)
                    if (!unit.IsDead()) unit.TakeBreakDamage(p.Amount, DamageType.Card_Ability, p.Owner);
            }),
            [SpecialAction.Frailty] = new Rule(Trigger.Hit, "次の幕に虚弱と武装解除を{0}ずつ付与", p =>
            {
                p.Next(p.Target, KeywordBuf.Weak, p.Amount);
                p.Next(p.Target, KeywordBuf.Disarm, p.Amount);
            }, "Weak_Keyword", "Disarm_Keyword"),
            [SpecialAction.Seal] = new Rule(Trigger.Hit, "次の幕に威力無効化を1付与",
                p => p.Next(p.Target, KeywordBuf.NullifyPower, 1)) { FixedAmount = true },
            [SpecialAction.Hex] = new Rule(Trigger.Hit, "次の幕に妖精を1、束縛を{0}付与", p =>
            {
                p.Next(p.Target, KeywordBuf.Fairy, 1);
                p.Next(p.Target, KeywordBuf.Binding, p.Amount);
            }, "Fairy_Keyword", "Binding_Keyword"),

            [SpecialAction.Cycle] = new Rule(Trigger.Use, "手元でコストが最も低いページを1枚捨て、ページを{0}枚引く", p =>
            {
                p.Owner.allyCardDetail.DiscardACardLowest();
                p.Owner.allyCardDetail.DrawCards(p.Amount);
            }, "DrawCard_Keyword"),
            [SpecialAction.Gambit] = new Rule(Trigger.Use, "手元でコストが最も高いページを1枚捨て、そのコストだけこのページの全ダイスの威力増加(最大{0})。手元にページがなければ1枚引く", p =>
            {
                var hand = p.Owner.allyCardDetail;
                var discard = hand.GetHand().OrderByDescending(c => c.GetCost()).FirstOrDefault();
                if (discard == null) hand.DrawCards(1);
                else
                {
                    int cost = discard.GetCost();
                    hand.DiscardACardByAbility(discard);
                    if (cost > 0) p.Power(Math.Min(p.Amount, cost));
                }
            }, "DrawCard_Keyword"),
            [SpecialAction.HandRefill] = new Rule(Trigger.Use, "手元にページが{0}枚になるまでページを引く", p =>
            {
                int needed = p.Amount - p.Owner.allyCardDetail.GetHand().Count;
                if (needed > 0) p.Owner.allyCardDetail.DrawCards(needed);
            }, "DrawCard_Keyword"),
            [SpecialAction.Insight] = new Rule(Trigger.Use, "ページを1枚引く。次の幕に瞬発を{0}得る", p =>
            {
                p.Owner.allyCardDetail.DrawCards(1);
                Keyword_Utilities.AddInstantNextScene(p.Owner, p.Amount);
            }, "DrawCard_Keyword", "BEPInstant"),
            [SpecialAction.Recharge] = new Rule(Trigger.Use, "充電を{0}得て光を1回復", p =>
            {
                p.Now(p.Owner, KeywordBuf.WarpCharge, p.Amount);
                p.Owner.cardSlotDetail.RecoverPlayPoint(1);
            }, "WarpCharge", "Energy_Keyword"),
            [SpecialAction.Overdrive] = new Rule(Trigger.Use, "充電を{0}消費してこのページの全ダイスの威力 +{0}。充電が足りなければ代わりに充電を{0}得る", p =>
            {
                var charge = p.Owner.bufListDetail.GetActivatedBuf(KeywordBuf.WarpCharge) as BattleUnitBuf_warpCharge;
                if (charge != null && charge.UseStack(p.Amount, true)) p.Power(p.Amount);
                else p.Now(p.Owner, KeywordBuf.WarpCharge, p.Amount);
            }, "WarpCharge"),
            [SpecialAction.Balance] = new Rule(Trigger.Use, "手元のページの枚数が残りの光より多ければ光を{0}回復。そうでなければページを{0}枚引く", p =>
            {
                if (p.Owner.allyCardDetail.GetHand().Count > p.Owner.PlayPoint) p.Owner.cardSlotDetail.RecoverPlayPoint(p.Amount);
                else p.Owner.allyCardDetail.DrawCards(p.Amount);
            }, "Energy_Keyword", "DrawCard_Keyword"),
            [SpecialAction.Resolve] = new Rule(Trigger.Use, "肯定的な感情コインを{0}枚獲得し、感情レベル+1だけ混乱抵抗値を回復", p =>
            {
                p.PositiveCoins(p.Owner);
                p.Owner.breakDetail.RecoverBreak(1 + p.Owner.emotionDetail.EmotionLevel);
            }),
            [SpecialAction.Baptism] = new Rule(Trigger.Use, "自分に付与されたこの幕の火傷と出血を全て解除し、体力を{0}回復", p =>
            {
                p.Owner.bufListDetail.RemoveBufAll(KeywordBuf.Burn);
                p.Owner.bufListDetail.RemoveBufAll(KeywordBuf.Bleeding);
                p.Owner.RecoverHP(p.Amount);
            }, "Burn_Keyword", "Bleeding_Keyword", "Recover_Keyword"),
            [SpecialAction.Berserk] = new Rule(Trigger.Lose, "次の幕にパワーを{0}、脆弱を1得る", p =>
            {
                p.Next(p.Owner, KeywordBuf.Strength, p.Amount);
                p.Next(p.Owner, KeywordBuf.Vulnerable, 1);
            }, "Strength_Keyword", "Vulnerable_Keyword"),

            [SpecialAction.Rally] = new Rule(Trigger.Use, "次の幕に味方全員がパワーを{0}得る", p =>
            {
                foreach (var ally in p.Allies) p.Next(ally, KeywordBuf.Strength, p.Amount);
            }, "Strength_Keyword"),
            [SpecialAction.Bulwark] = new Rule(Trigger.Use, "この幕に味方全員が保護と混乱保護を{0}ずつ得る", p =>
            {
                foreach (var ally in p.Allies)
                {
                    p.Now(ally, KeywordBuf.Protection, p.Amount);
                    p.Now(ally, KeywordBuf.BreakProtection, p.Amount);
                }
            }, "Protection_Keyword", "BreakProtection_Keyword"),
            [SpecialAction.Rescue] = new Rule(Trigger.Use, "体力の割合が最も低い味方1名の体力を{0}回復。次の幕にその味方がクイックを2得る", p =>
            {
                var ally = p.Allies.OrderBy(unit => unit.hp / Math.Max(1, unit.MaxHp)).FirstOrDefault();
                if (ally == null) return;
                ally.RecoverHP(p.Amount);
                p.Next(ally, KeywordBuf.Quickness, 2);
            }, "Quickness_Keyword", "Recover_Keyword"),
            [SpecialAction.Supply] = new Rule(Trigger.Use, "光が最も少ない味方1名が光を{0}回復し、ページを1枚引く", p =>
            {
                var ally = p.Allies.OrderBy(unit => unit.PlayPoint).FirstOrDefault();
                if (ally == null) return;
                ally.cardSlotDetail.RecoverPlayPoint(p.Amount);
                ally.allyCardDetail.DrawCards(1);
            }, "Energy_Keyword", "DrawCard_Keyword"),
            [SpecialAction.Inspiration] = new Rule(Trigger.Win, "味方全員が肯定的な感情コインを{0}枚獲得。手元のページが最も少ない味方1名がページを1枚引く", p =>
            {
                var allies = p.Allies;
                foreach (var ally in allies) p.PositiveCoins(ally);
                allies.OrderBy(unit => unit.allyCardDetail.GetHand().Count).FirstOrDefault()?.allyCardDetail.DrawCards(1);
            }, "DrawCard_Keyword"),
            [SpecialAction.Evasion] = new Rule(Trigger.Use, "次の幕に味方全員が瞬発を{0}得る", p =>
            {
                foreach (var ally in p.Allies) Keyword_Utilities.AddInstantNextScene(ally, p.Amount);
            }, "BEPInstant"),
            [SpecialAction.Binding] = new Rule(Trigger.Use, "次の幕に敵全員に束縛を{0}付与し、自分はクイックを{0}得る", p =>
            {
                foreach (var enemy in p.Enemies) p.Next(enemy, KeywordBuf.Binding, p.Amount);
                p.Next(p.Owner, KeywordBuf.Quickness, p.Amount);
            }, "Binding_Keyword", "Quickness_Keyword"),
            [SpecialAction.Unravel] = new Rule(Trigger.Use, "味方全員のこの幕の虚弱と武装解除を全て解除。次の幕に味方全員が忍耐を{0}得る", p =>
            {
                foreach (var ally in p.Allies)
                {
                    ally.bufListDetail.RemoveBufAll(KeywordBuf.Weak);
                    ally.bufListDetail.RemoveBufAll(KeywordBuf.Disarm);
                    p.Next(ally, KeywordBuf.Endurance, p.Amount);
                }
            }, "Weak_Keyword", "Disarm_Keyword", "Endurance_Keyword"),
            [SpecialAction.Refuge] = new Rule(Trigger.Use, "混乱抵抗値が最も低い味方1名の混乱抵抗値を{0}回復。この幕にその味方が混乱保護を3得る", p =>
            {
                var ally = p.Allies.OrderBy(unit => unit.breakDetail.breakGauge).FirstOrDefault();
                if (ally == null) return;
                ally.breakDetail.RecoverBreak(p.Amount);
                p.Now(ally, KeywordBuf.BreakProtection, 3);
            }, "BreakProtection_Keyword"),
            [SpecialAction.BattleOrder] = new Rule(Trigger.Win, "次の幕に味方全員がマッチに勝利したダイスと同じタイプの威力増加を{0}得る。守備ダイスなら忍耐を得る", p =>
            {
                KeywordBuf buff;
                switch (p.Card.currentBehavior?.Detail)
                {
                    case BehaviourDetail.Slash: buff = KeywordBuf.SlashPowerUp; break;
                    case BehaviourDetail.Penetrate: buff = KeywordBuf.PenetratePowerUp; break;
                    case BehaviourDetail.Hit: buff = KeywordBuf.HitPowerUp; break;
                    default: buff = KeywordBuf.Endurance; break;
                }
                foreach (var ally in p.Allies) p.Next(ally, buff, p.Amount);
            }, "SlashPowerUp", "PenetratePowerUp", "HitPowerUp", "Endurance_Keyword")
        };

        internal static bool Valid(ExplorationEffect effect) =>
            Rules.TryGetValue(effect.Special, out var rule) && rule.When == effect.When &&
            effect.Amount > 0 && effect.Amount <= 99 && (effect.Amount == 1 || !rule.FixedAmount);

        internal static bool FitsRange(ExplorationEffect effect, CardRange range)
        {
            if (range != CardRange.FarArea && range != CardRange.FarAreaEach) return true;
            // The area manager cannot replay the current die or accept a defensive roll.
            return (effect.When == Trigger.Use || effect.When == Trigger.Hit) &&
                effect.Special != SpecialAction.Reuse && effect.Special != SpecialAction.Rearguard;
        }

        internal static string Text(ExplorationEffect effect)
        {
            bool repeated = effect.When == Trigger.Hit || effect.When == Trigger.Win || effect.When == Trigger.Lose;
            return effect.Timing + string.Format(Rules[effect.Special].Text, effect.Amount) +
                (repeated ? " (このページにつき1回)" : "");
        }

        internal static string[] Keywords(ExplorationEffect effect) => Rules[effect.Special].Keywords;

        internal static void Apply(ExplorationEffect effect, BattlePlayingCardDataInUnitModel card, BattleUnitModel areaVictim)
        {
            // An inscription can put a single-target ability onto a mass attack.
            // Check the actual page at execution as well as during generation.
            if (card?.owner == null || card.isDestroyed || !FitsRange(effect, card.card?.GetSpec()?.Ranged ?? CardRange.Near)) return;
            var play = new Play(card, areaVictim ?? card.target, effect.Amount);
            if (effect.When == Trigger.Clash && play.OpposingCard == null) return;
            if (effect.When == Trigger.Hit && play.Target == null) return;
            Rules[effect.Special].Run(play);
        }

        private sealed class Play
        {
            internal readonly BattlePlayingCardDataInUnitModel Card;
            internal readonly BattleUnitModel Target;
            internal readonly int Amount;
            internal BattleUnitModel Owner => Card.owner;
            internal BattlePlayingCardDataInUnitModel OpposingCard => Target?.currentDiceAction;
            internal List<BattleUnitModel> Allies => BattleObjectManager.instance.GetAliveList(Owner.faction);
            internal List<BattleUnitModel> Enemies => BattleObjectManager.instance.GetAliveList_opponent(Owner.faction);

            internal Play(BattlePlayingCardDataInUnitModel card, BattleUnitModel target, int amount)
            {
                Card = card;
                Target = target;
                Amount = amount;
            }

            internal void Now(BattleUnitModel unit, KeywordBuf buff, int amount) =>
                unit.bufListDetail.AddKeywordBufThisRoundByCard(buff, amount, Owner);

            internal void Next(BattleUnitModel unit, KeywordBuf buff, int amount) =>
                unit.bufListDetail.AddKeywordBufByCard(buff, amount, Owner);

            internal void Power(int power) =>
                Card.ApplyDiceStatBonus(DiceMatch.AllDice, new DiceStatBonus { power = power });

            internal void PositiveCoins(BattleUnitModel unit)
            {
                int gained = unit.emotionDetail.CreateEmotionCoin(EmotionCoinType.Positive, Amount);
                var log = unit.battleCardResultLog;
                if (gained > 0 && log?.playingCard == Card) log.AddEmotionCoin(EmotionCoinType.Positive, gained);
            }

            internal void Append(BehaviourDetail detail, int maximum)
            {
                // Allocate a plain roll with a fresh log index. CopyDiceBehaviour
                // shares ability instances and assumes the source has already rolled.
                int index = Card.card?.XmlData?.DiceBehaviourList?.Count ?? 0;
                if (Card.currentBehavior != null) index = Math.Max(index, Card.currentBehavior.Index + 1);
                foreach (var other in Card.cardBehaviorQueue) index = Math.Max(index, other.Index + 1);
                var roll = new GeneratedDie { Detail = detail, Min = 1, Max = maximum };
                var die = new BattleDiceBehavior { behaviourInCard = roll.ToXml() };
                die.SetIndex(index);
                Card.AddDice(die);
            }
        }
    }
}
