using System;
using System.Collections.Generic;
using System.Linq;
using BEPKeywordSet;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    internal static class ExplorationPassives
    {
        // IDs are serialized on acquired key pages. Only answer exact package
        // lookups so these private passives never enter the main passive pool.
        private static PassiveXmlInfo Skill(int id, int tier, string name, string description) =>
            new PassiveXmlInfo
            {
                workshopID = ExplorationGenerator.PackageId, _id = id, level = tier, cost = tier,
                rare = (Rarity)((tier - 1) / 2), CanGivePassive = false, CanReceivePassive = false,
                script = "BEPFTUExplore", name = name, desc = description
            };

        private static readonly PassiveXmlInfo[] All =
        {
            Skill(1, 1, "細道の勘", "速度 +1"),
            Skill(2, 1, "止血帯", "幕の開始時、体力が最大値の50%以下なら体力を2回復する。"),
            Skill(3, 1, "深呼吸", "毎幕、最初に攻撃を的中させたとき、混乱抵抗値を2回復する。"),
            Skill(4, 1, "繕った上着", "最初の幕に保護を2得る。"),
            Skill(5, 1, "出発の合図", "最初の幕にクイックを3得る。"),
            Skill(6, 1, "折り目", "最初の幕の開始時、ページを1枚引く。"),
            Skill(7, 1, "耳栓", "攻撃で受ける混乱ダメージ量 -1"),
            Skill(8, 1, "逃げ足", "毎幕、最初にマッチに敗北したとき、次の幕にクイックを2得る。"),

            Skill(9, 2, "火打ち石", "毎幕、最初に攻撃を的中させた相手に火傷を1付与する。"),
            Skill(10, 2, "欠けた刃", "毎幕、最初に攻撃を的中させた相手に次の幕に出血を2付与する。"),
            Skill(11, 2, "革手袋", "防御ダイスでマッチに勝利するたびに体力を2回復する。"),
            Skill(12, 2, "平常心", "毎幕、最初にマッチに勝利したとき、混乱抵抗値を3回復する。"),
            Skill(13, 2, "踏ん張り", "毎幕、最初にマッチに敗北したとき、次の幕に忍耐を1得る。"),
            Skill(14, 2, "手軽な細工", "元のコストが1以下のページのダイスの最小値 +1"),
            Skill(15, 2, "先手必勝", "最初の幕に攻撃で与えるダメージ量 +2"),

            Skill(16, 3, "痺れ薬", "毎幕、最初に攻撃を的中させた相手に次の幕に麻痺を1付与する。"),
            Skill(17, 3, "毒見役", "毒がある相手に対する攻撃ダイスの威力 +1"),
            Skill(18, 3, "紙一重", "回避ダイスの威力 +1"),
            Skill(19, 3, "鉄の構え", "防御ダイスの威力 +1"),
            Skill(20, 3, "傷口を狙う", "出血がある相手に攻撃で与えるダメージ量 +2"),
            Skill(21, 3, "残り火", "火傷がある相手に攻撃で与える混乱ダメージ量 +2"),
            Skill(22, 3, "身代わりの鞘", "毎幕、最初にマッチに敗北した相手に次の幕に武装解除を1付与する。"),

            Skill(23, 4, "毒針", "毎幕、最初に攻撃を的中させた相手に毒を1付与する。"),
            Skill(24, 4, "窮地の機転", "体力が最大値の25%以下なら全ダイス威力 +1"),
            Skill(25, 4, "二段構え", "毎幕、2回目に攻撃を的中させたとき、光を1回復する。"),
            Skill(26, 4, "報酬の前借り", "敵を倒したとき、体力を8回復する。"),
            Skill(27, 4, "変則手順", "反撃ダイスと拡張ダイスの威力 +1"),
            Skill(28, 4, "抜け駆け", "毎幕、最初にマッチに勝利したとき、次の幕に瞬発を1得る。"),
            Skill(29, 4, "裏地の鉄板", "攻撃で受けるダメージ量 -1"),

            Skill(30, 5, "流し斬り", "斬撃ダイスの威力 +1"),
            Skill(31, 5, "一点穿ち", "貫通ダイスの威力 +1"),
            Skill(32, 5, "重心移動", "打撃ダイスの威力 +1"),
            Skill(33, 5, "交代勤務", "偶数幕の開始時、ページを1枚引く。"),
            Skill(34, 5, "負けず嫌い", "毎幕、最初にマッチに敗北したとき、次の幕にパワーを1得る。"),
            Skill(35, 5, "筋を断つ", "毎幕、最初に攻撃を的中させた相手に次の幕に虚弱を1付与する。"),
            Skill(36, 5, "無傷の矜持", "体力が最大値なら全ダイス威力 +1"),

            Skill(37, 6, "先読み", "速度が5以上のとき、ダイスの最小値 +2"),
            Skill(38, 6, "予備電源", "光の最大値 +1"),
            Skill(39, 6, "最後の栞", "幕の終了時、手元のページが2枚以下ならページを1枚引く。"),
            Skill(40, 6, "手順の復習", "毎幕、2回目にマッチに勝利したとき、ページを1枚引く。"),
            Skill(41, 6, "臨時便", "奇数幕の終了時、次の幕に瞬発を2得る。"),
            Skill(42, 6, "毒の返礼", "毎幕、最初に自分に攻撃でダメージを与えた相手に毒を2付与する。"),
            Skill(43, 6, "追い風", "速度が6以上のとき、攻撃ダイスの威力 +1"),

            Skill(44, 7, "高価な道具", "元のコストが3以上のページのダイス威力 +1"),
            Skill(45, 7, "籠城", "幕の開始時、体力が最大値の50%以下なら保護と混乱保護を2ずつ得る。"),
            Skill(46, 7, "三拍子", "3の倍数の幕に速度ダイススロット +1"),
            Skill(47, 7, "弔いの鐘", "他の味方が死亡したとき、次の幕にパワーと忍耐を1ずつ得る。"),
            Skill(48, 7, "一息つこう", "敵を混乱させたとき、光を1回復し、ページを1枚引く。"),
            Skill(49, 7, "沸点", "感情レベルが3以上なら全ダイス威力 +1"),
            Skill(50, 7, "締め切り", "毎幕、最初にマッチに勝利した相手に次の幕に束縛と脆弱を2ずつ付与する。")
        };

        internal static List<int> Select(Random random, int tier, int count)
        {
            var pool = All.Where(x => x.level == tier).ToList();
            var result = new List<int> { pool[random.Next(pool.Count)]._id };
            pool = All.Where(x => x.level <= tier && x._id != result[0]).ToList();
            while (result.Count < count)
            {
                int index = random.Next(pool.Count);
                result.Add(pool[index]._id);
                pool.RemoveAt(index);
            }
            return result;
        }

        [HarmonyPatch(typeof(PassiveXmlList), nameof(PassiveXmlList.GetData), typeof(LorId))]
        private static class Lookup
        {
            private static bool Prefix(LorId id, ref PassiveXmlInfo __result)
            {
                if (id?.packageId != ExplorationGenerator.PackageId) return true;
                __result = Array.Find(All, x => x._id == id.id);
                return false;
            }
        }
    }

    // Ruina sets PassiveAbilityBase.id from the individual PassiveXmlInfo
    // before Init. Each equipped ability has its own per-Scene counters.
    public sealed class PassiveAbility_BEPFTUExplore : PassiveAbilityBase
    {
        private int hits, wins, losses, received;
        private int Round => Singleton<StageController>.Instance.RoundTurn;
        private void Now(KeywordBuf buf, int amount) => owner.bufListDetail.AddKeywordBufThisRoundByEtc(buf, amount, owner);
        private void Next(KeywordBuf buf, int amount) => owner.bufListDetail.AddKeywordBufByEtc(buf, amount, owner);

        public override int GetSpeedDiceAdder(int speedDiceResult) => id.id == 1 ? 1 : 0;
        public override int GetBreakDamageReduction(BattleDiceBehavior behavior) => id.id == 7 ? 1 : 0;
        public override int GetDamageReduction(BattleDiceBehavior behavior) => id.id == 29 ? 1 : 0;
        public override int MaxPlayPointAdder() => id.id == 38 ? 1 : 0;
        public override int SpeedDiceNumAdder() => id.id == 46 && Round > 0 && Round % 3 == 0 ? 1 : 0;

        public override void OnRoundStart()
        {
            hits = wins = losses = received = 0;
            switch (id.id)
            {
                case 2: if (owner.hp <= owner.MaxHp / 2f) owner.RecoverHP(2); break;
                case 4: if (Round == 1) Now(KeywordBuf.Protection, 2); break;
                case 5: if (Round == 1) Now(KeywordBuf.Quickness, 3); break;
                case 6: if (Round == 1) owner.allyCardDetail.DrawCards(1); break;
                case 33: if (Round % 2 == 0) owner.allyCardDetail.DrawCards(1); break;
                case 45:
                    if (owner.hp <= owner.MaxHp / 2f)
                    {
                        Now(KeywordBuf.Protection, 2);
                        Now(KeywordBuf.BreakProtection, 2);
                    }
                    break;
            }
        }

        public override void OnRoundEnd()
        {
            if (id.id == 39 && owner.allyCardDetail.Hand().Count <= 2) owner.allyCardDetail.DrawCards(1);
            if (id.id == 41 && Round % 2 == 1) Keyword_Utilities.AddInstantNextScene(owner, 2);
        }

        public override void BeforeRollDice(BattleDiceBehavior behavior)
        {
            var card = behavior.card;
            bool boost;
            switch (id.id)
            {
                case 14:
                    if (card?.card?.GetSpec().Cost <= 1) behavior.ApplyDiceStatBonus(new DiceStatBonus { min = 1 });
                    return;
                case 17: boost = IsAttackDice(behavior.Detail) && Keyword_Utilities.HasPoison(card?.target); break;
                case 18: boost = behavior.Detail == BehaviourDetail.Evasion; break;
                case 19: boost = behavior.Detail == BehaviourDetail.Guard; break;
                case 24: boost = owner.hp <= owner.MaxHp / 4f; break;
                case 27: boost = DiceUtilities.IsNonStandardDie(behavior); break;
                case 30: boost = behavior.Detail == BehaviourDetail.Slash; break;
                case 31: boost = behavior.Detail == BehaviourDetail.Penetrate; break;
                case 32: boost = behavior.Detail == BehaviourDetail.Hit; break;
                case 36: boost = owner.hp >= owner.MaxHp; break;
                case 37:
                    if (card?.speedDiceResultValue >= 5) behavior.ApplyDiceStatBonus(new DiceStatBonus { min = 2 });
                    return;
                case 43: boost = card?.speedDiceResultValue >= 6 && IsAttackDice(behavior.Detail); break;
                case 44: boost = card?.card?.GetSpec().Cost >= 3; break;
                case 49: boost = owner.emotionDetail.EmotionLevel >= 3; break;
                default: return;
            }
            if (boost) behavior.ApplyDiceStatBonus(new DiceStatBonus { power = 1 });
        }

        public override void BeforeGiveDamage(BattleDiceBehavior behavior)
        {
            if (!IsAttackDice(behavior.Detail)) return;
            var buffs = behavior.card?.target?.bufListDetail;
            if (id.id == 15 && Round == 1 || id.id == 20 && buffs?.GetActivatedBuf(KeywordBuf.Bleeding)?.stack > 0)
                behavior.ApplyDiceStatBonus(new DiceStatBonus { dmg = 2 });
            if (id.id == 21 && buffs?.GetActivatedBuf(KeywordBuf.Burn)?.stack > 0)
                behavior.ApplyDiceStatBonus(new DiceStatBonus { breakDmg = 2 });
        }

        public override void OnSucceedAttack(BattleDiceBehavior behavior)
        {
            hits++;
            if (id.id == 25 && hits == 2) owner.cardSlotDetail.RecoverPlayPoint(1);
            if (hits != 1) return;
            var target = behavior.card?.target;
            switch (id.id)
            {
                case 3: owner.breakDetail.RecoverBreak(2); break;
                case 9: target?.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Burn, 1, owner); break;
                case 10: target?.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Bleeding, 2, owner); break;
                case 16: target?.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Paralysis, 1, owner); break;
                case 23: Keyword_Utilities.AddPoison(target, 1); break;
                case 35: target?.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Weak, 1, owner); break;
            }
        }

        public override void OnWinParrying(BattleDiceBehavior behavior)
        {
            wins++;
            if (id.id == 11 && behavior.Detail == BehaviourDetail.Guard) owner.RecoverHP(2);
            if (id.id == 40 && wins == 2) owner.allyCardDetail.DrawCards(1);
            if (wins != 1) return;
            if (id.id == 12) owner.breakDetail.RecoverBreak(3);
            if (id.id == 28) Keyword_Utilities.AddInstantNextScene(owner, 1);
            if (id.id == 50)
            {
                var target = behavior.card?.target;
                target?.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Binding, 2, owner);
                target?.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Vulnerable, 2, owner);
            }
        }

        public override void OnLoseParrying(BattleDiceBehavior behavior)
        {
            if (++losses != 1) return;
            switch (id.id)
            {
                case 8: Next(KeywordBuf.Quickness, 2); break;
                case 13: Next(KeywordBuf.Endurance, 1); break;
                case 22: behavior.card?.target?.bufListDetail.AddKeywordBufByEtc(KeywordBuf.Disarm, 1, owner); break;
                case 34: Next(KeywordBuf.Strength, 1); break;
            }
        }

        public override void OnTakeDamageByAttack(BattleDiceBehavior atkDice, int dmg)
        {
            if (id.id == 42 && dmg > 0 && ++received == 1) Keyword_Utilities.AddPoison(atkDice?.card?.owner, 2);
        }

        public override void OnKill(BattleUnitModel target)
        {
            if (id.id == 26 && target.faction != owner.faction) owner.RecoverHP(8);
        }

        public override void OnDieOtherUnit(BattleUnitModel unit)
        {
            if (id.id != 47 || unit == owner || unit.faction != owner.faction) return;
            Next(KeywordBuf.Strength, 1);
            Next(KeywordBuf.Endurance, 1);
        }

        public override void OnMakeBreakState(BattleUnitModel target)
        {
            if (id.id != 48 || target.faction == owner.faction) return;
            owner.cardSlotDetail.RecoverPlayPoint(1);
            owner.allyCardDetail.DrawCards(1);
        }
    }
}
