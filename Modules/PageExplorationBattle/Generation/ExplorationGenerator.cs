using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;
using BEPFTU.Base;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    internal static class ExplorationGenerator
    {
        internal const string PackageId = "bep.fairytechutil.pageexplorationbattle";
        private static GeneratedDie[] dice;
        private static ExplorationEffect[] pages, pagesWithBurns, abilities;
        private static double incinerationChance;
        private static readonly int[] MinimumAttack = new int[(int)Rarity.Unique + 1];

        private static readonly string[] Crews =
            "灰雨 夜更け 銀糸 朝霧 遠雷 薄氷 砂時計 狐火 古鐘 袖口 白墨 黒檀 帳尻 黄昏 雨宿り 書き置き 螺子 錆色 裏通り 霜月 道化 月影 夜明け 波止場 夕凪 迷路 合鍵 掛け橋".Split(' ');
        private static readonly string[] Roles =
            "のフィクサー の工房員 会の構成員 事務所の所長 事務所のフィクサー の案内人 の配達員 会の幹部 の調査員 の仲介人".Split(' ');
        private static readonly string[] Names =
            "ムギ スイ リオ ナオ ハユン ユラ イソル クオン ナビ ミラ レオ サビ ロアン セン リン セナ セト ミナ トワ ソウン イリヤ エノ コハク マロ ユイン アンリ ルカ シオン フェイ ジュノ アオ イブ ノア エダ".Split(' ');
        private static readonly string[] Qualities = "静か 鮮やか 無謀 大胆 冷静 執拗 軽率 豪快 冷徹 乱暴 綿密 慎重 正確 華麗 無骨 強引".Split(' ');
        private static readonly string[] Styles = "素人 玄人 正義の味方 達人 職人 反撃 切り札 必殺技 挨拶 手加減 冗談 脅し".Split(' ');
        private static readonly string[] Moves =
            "一撃 足払い 追撃 体当たり 踏み込み 牽制 一閃 強襲 身構え 強打 横薙ぎ 前進 防御 突撃 準備 一手 連撃 間合い 奇襲 決断 予告 横取り 仕返し 呼吸 手口 突破 集中 抵抗".Split(' ');
        // Ordinary, non-unique appearances provided by the game. All support melee.
        private static readonly string[][] Skins =
        {
            new[] { "YunUnit1", "YunUnit2", "YunUnit3" }, new[] { "HookUnit1", "HookUnit2", "YunUnit1" },
            new[] { "ZweiUnit1", "3rdFixer_1", "3rdFixer_2", "3rdFixer_3" },
            new[] { "WorkshopFixer", "ZweiUnit1", "ShiFixer" }, new[] { "ShiFixer", "SevenUnit", "IndexUnit" },
            new[] { "LiuSection2Unit", "Liu1Unit", "ClassOneFixer" }, new[] { "HanaUnit", "ClassOneFixer", "Liu1Unit" }
        };
        private static readonly string[][] Art =
        {
            new[] { "Iron", "Yun", "Hook" }, new[] { "Pierr", "Street" }, new[] { "Molar", "Stray" },
            new[] { "Dawn", "Gaze", "Kurokumo" }, new[] { "Shi", "Sweepers", "Puppet" },
            new[] { "Cane", "Liu1_", "Liu2_" }, new[] { "Hana", "IndexSecond" }
        };

        internal static void Initialize() => Load(Path.Combine(ModPaths.ModRoot, "BEPFTU.PageExplorationBattle"));

        internal static void Load(string directory)
        {
            var rolls = Read<GeneratedDie>(directory, "Dice", "Dice");
            double burnChance = 0.05;
            var pageEffects = Read<ExplorationEffect>(directory, "PageEffects", "Effects", reader =>
            {
                var chance = reader.GetAttribute("IncinerationChance");
                if (chance != null) burnChance = XmlConvert.ToDouble(chance);
                if (!(burnChance >= 0 && burnChance <= 1))
                    throw new InvalidDataException("PageEffects.xml: IncinerationChance must be between 0 and 1.");
            });
            var dieEffects = Read<ExplorationEffect>(directory, "DiceEffects", "Effects");
            foreach (var die in rolls)
                if (die.Detail == BehaviourDetail.None || die.Min < 1 || die.Max < die.Min || die.Max > 99 ||
                    die.Points < 1 || !ValidWeight(die.Weight) || die.MinRarity < Rarity.Common || die.MinRarity > Rarity.Unique ||
                    die.Effect != null || (die.Trait == DieTrait.Subtractive && !die.Attack) ||
                    die.CoinPower < -99 || die.CoinPower > 99 || die.Coin != (die.CoinPower != 0))
                    throw new InvalidDataException("Dice.xml: invalid die (" + die.Detail + ", " + die.Trait + ").");
            foreach (var effect in pageEffects) effect.Validate(true);
            foreach (var effect in dieEffects) effect.Validate(false);
            // Disabled candidates must not influence the opening reserve or the target price.
            rolls = rolls.Where(d => d.Weight > 0).ToArray();
            var first = rolls.Where(d => d.Trait == DieTrait.Normal && d.Attack).ToArray();
            if (!first.Any(d => d.MinRarity == Rarity.Common && d.Points <= Budget(1, Rarity.Common, 0)))
                throw new InvalidDataException("Dice.xml: at least one Common normal attack die must cost 10 points or less.");
            for (int i = 0; i < MinimumAttack.Length; i++)
                MinimumAttack[i] = first.Where(d => (int)d.MinRarity <= i).Min(d => d.Points);
            dice = rolls;
            pagesWithBurns = pageEffects.Where(e => e.Weight > 0).ToArray();
            pages = pagesWithBurns.Where(e => e.When != Trigger.Incinerate).ToArray();
            incinerationChance = pages.Length == pagesWithBurns.Length ? 0 : burnChance;
            abilities = dieEffects.Where(e => e.Weight > 0).ToArray();
        }

        private static T[] Read<T>(string directory, string file, string root, Action<XmlReader> readRoot = null)
        {
            var path = Path.Combine(directory, file + ".xml");
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using (var reader = XmlReader.Create(path, settings))
            {
                reader.MoveToContent();
                readRoot?.Invoke(reader);
                var values = (T[])new XmlSerializer(typeof(T[]), new XmlRootAttribute(root)).Deserialize(reader);
                if (values == null || values.Length == 0) throw new InvalidDataException("Empty table: " + path);
                return values;
            }
        }

        internal static int Budget(int danger, Rarity rarity, int cost) =>
            10 + (danger - 1) * 3 + 2 * (int)rarity + cost * 5;

        internal static int GuestStatTenths(int danger) => danger == 7 ? 20 : danger == 6 ? 15 : danger == 5 ? 12 : 10;

        internal static (int Min, int Max) GuestCount(int danger)
        {
            switch (danger)
            {
                case 1: return (1, 3);
                case 2: return (2, 3);
                case 3: return (3, 4);
                default:
                    if (danger < 4 || danger > 7) throw new ArgumentOutOfRangeException(nameof(danger));
                    return (3, 5);
            }
        }

        private static EquipRangeType PickBookRange(int danger, Random random)
        {
            if (danger < 3) return EquipRangeType.Melee;
            // 10% ranged + half of 30% hybrid keeps the former 25% ranged share.
            int roll = random.Next(10);
            if (roll == 0) return EquipRangeType.Range;
            return roll < 4 ? EquipRangeType.Hybrid : EquipRangeType.Melee;
        }

        private static CardRange PickRange(GeneratedBook book, Rarity rank, int cost, Random random)
        {
            // Both specializations may equip mass attacks under Ruina's deck rules.
            if (book.Danger >= 5 && rank >= Rarity.Rare && random.Next(100) < 5 * (cost + 1))
                return random.Next(2) == 0 ? CardRange.FarArea : CardRange.FarAreaEach;
            if (book.RangeType == EquipRangeType.Range) return CardRange.Far;
            return book.RangeType == EquipRangeType.Hybrid && random.Next(2) == 0 ? CardRange.Far : CardRange.Near;
        }

        private static SpeedSkill PickSpeed(int danger, Rarity rarity, Random random)
        {
            if (danger < 3 || (danger == 3 && rarity < Rarity.Rare)) return SpeedSkill.None;
            int roll = random.Next(100);
            switch (danger)
            {
                case 3: return roll < 50 ? SpeedSkill.Speed : SpeedSkill.None;
                case 4: return roll < 75 ? SpeedSkill.Speed : SpeedSkill.None;
                case 5: return roll < 80 ? SpeedSkill.Speed : roll < 90 ? SpeedSkill.Speed2 : SpeedSkill.Speed3;
                case 6: return roll < 50 ? SpeedSkill.Speed : roll < 70 ? SpeedSkill.Speed2 : SpeedSkill.Speed3;
                default: return roll < 20 ? SpeedSkill.Speed : roll < 60 ? SpeedSkill.Speed2 : SpeedSkill.Speed3;
            }
        }

        internal static int CopyLimit(Rarity rarity) => rarity == Rarity.Unique ? 1 : rarity == Rarity.Rare ? 2 : 3;
        private static T Pick<T>(Random random, IList<T> list) => list[random.Next(list.Count)];

        internal static bool ValidWeight(float weight) => weight >= 0 && !float.IsInfinity(weight);

        // Accumulating single-precision XML weights in double precision also
        // keeps the sum finite for very large, individually valid weights.
        private static T WeightedPick<T>(Random random, List<T> candidates, Func<T, float> weight)
        {
            double total = 0;
            foreach (var candidate in candidates) total += weight(candidate);
            double ticket = random.NextDouble() * total;
            foreach (var candidate in candidates)
                if ((ticket -= weight(candidate)) < 0) return candidate;
            return candidates[candidates.Count - 1];
        }

        private static Rarity Rank(Random random, int danger)
        {
            int roll = random.Next(100);
            if (roll < 1 + danger * 2) return Rarity.Unique;
            if (roll < 10 + danger * 5) return Rarity.Rare;
            return roll < 40 + danger * 5 ? Rarity.Uncommon : Rarity.Common;
        }

        internal static GeneratedBook Starter(Random random, Func<int> nextId) => new GeneratedBook
        {
            Id = nextId(), Name = "探索司書・" + Pick(random, Names), Rarity = Rarity.Common, Danger = 1,
            Skin = Pick(random, Skins[0]), Hp = 52, Break = 26, SpeedMin = 2, SpeedMax = 5, Light = 3,
            RangeType = EquipRangeType.Melee,
            Slash = AtkResist.Normal, Pierce = AtkResist.Normal, Blunt = AtkResist.Normal,
            SlashBreak = AtkResist.Normal, PierceBreak = AtkResist.Normal, BluntBreak = AtkResist.Normal,
            Passives = ExplorationPassives.Select(random, 1, 1)
        };

        private static AtkResist[] Resistances(Random random, int danger)
        {
            int weak = random.Next(3);
            int strong = (weak + random.Next(1, 3)) % 3;
            var result = new[] { AtkResist.Normal, AtkResist.Normal, AtkResist.Normal };
            if (danger <= 5) result[weak] = danger == 1 ? AtkResist.Weak : AtkResist.Vulnerable;
            if (danger <= 2) result[3 - weak - strong] = AtkResist.Vulnerable;
            if (danger >= 3) result[strong] = danger >= 6 && random.Next(3) == 0 ? AtkResist.Resist : AtkResist.Endure;
            if (danger == 7) result[weak] = AtkResist.Endure;
            return result;
        }

        private static GeneratedBook MakeBook(int id, int danger, Random random, bool boss)
        {
            var rarity = boss ? Rarity.Unique : Rank(random, danger);
            var health = Resistances(random, danger);
            var stagger = Resistances(random, danger);
            return new GeneratedBook
            {
                Id = id, Name = (boss ? "BOSS " : "") + Pick(random, Crews) + Pick(random, Roles) + " " + Pick(random, Names),
                Rarity = rarity, Danger = danger, Skin = Pick(random, Skins[danger - 1]),
                Hp = 31 + 9 * danger + random.Next(-4, 5) + (int)rarity * 2,
                Break = 15 + 5 * danger + random.Next(-2, 3) + (int)rarity,
                SpeedMin = 1 + danger / 3, SpeedMax = 3 + (danger + 1) / 2 + random.Next(2),
                SpeedPassive = PickSpeed(danger, rarity, random), RangeType = PickBookRange(danger, random),
                Light = danger >= 6 && rarity >= Rarity.Rare && random.Next(2) == 0 ? 4 : 3,
                Slash = health[0], Pierce = health[1], Blunt = health[2],
                SlashBreak = stagger[0], PierceBreak = stagger[1], BluntBreak = stagger[2],
                Passives = ExplorationPassives.Select(random, danger, (danger + 1) / 2)
            };
        }

        internal static List<GeneratedGuest> CreateEncounter(int danger, bool boss, Random random, Func<int> nextId)
        {
            var counts = GuestCount(danger);
            int count = boss ? 3 : random.Next(counts.Min, counts.Max + 1);
            var party = new List<GeneratedGuest>(count);
            for (int i = 0; i < count; i++)
                party.Add(CreateGuest(danger, random, nextId, boss && i == 0));
            return party;
        }

        internal static GeneratedGuest Create(int danger, Random random, Func<int> nextId) =>
            CreateGuest(danger, random, nextId, false);

        private static GeneratedGuest CreateGuest(int danger, Random random, Func<int> nextId, bool boss)
        {
            if (danger < 1 || danger > 7) throw new ArgumentOutOfRangeException(nameof(danger));
            if (dice == null) throw new InvalidOperationException("Exploration tables have not been loaded.");
            var guest = new GeneratedGuest { IsBoss = boss, Book = MakeBook(nextId(), danger, random, boss) };
            // Start with one of each Light cost, then mix in repeats and fresh pages.
            // This also allows a nine-card deck consisting solely of unique pages.
            var remaining = new List<int>();
            bool singleton = false;
            while (guest.Deck.Count < 9)
            {
                if (!singleton && guest.Cards.Count >= 4 && remaining.Count != 0 && random.Next(4) != 0)
                {
                    int index = random.Next(remaining.Count);
                    guest.Deck.Add(remaining[index]);
                    remaining.RemoveAt(index);
                    continue;
                }
                int cost = guest.Cards.Count < 4 ? guest.Cards.Count : random.Next(1, 3);
                // Once the deck has a duplicate, Singleton can no longer activate.
                // Conversely, finish a Singleton deck with distinct prints only.
                var page = MakeCard(nextId(), cost, guest.Book, random, boss, guest.Cards.Count == guest.Deck.Count);
                if (page.Effect?.Condition == EffectCondition.Singleton) singleton = true;
                guest.Cards.Add(page);
                guest.Deck.Add(page.Id);
                for (int copy = 1; copy < CopyLimit(page.Rarity); copy++) remaining.Add(page.Id);
            }
            return guest;
        }

        private static bool IsOpeningDie(GeneratedDie die) =>
            die.Attack && !die.Coin && die.Trait != DieTrait.Counter;

        private static string PageName(Random random)
        {
            int form = random.Next(3);
            return (form == 0 ? Pick(random, Qualities) + "な" :
                form == 1 ? Pick(random, Crews) + "の" : Pick(random, Styles) + "っぽい") + Pick(random, Moves);
        }

        private static GeneratedCard MakeCard(int id, int cost, GeneratedBook book, Random random, bool boss, bool allowSingleton)
        {
            int danger = book.Danger;
            var rank = Rank(random, danger);
            int budget = Budget(danger, rank, cost);
            int maxRoll = 2 + 2 * danger + cost + (rank >= Rarity.Rare ? 1 : 0);
            if (boss)
            {
                // Raise the early-tier roll ceiling alongside the point budget
                // so the boss can spend its extra points on stronger dice.
                budget = budget * 3 / 2;
                maxRoll = maxRoll * 3 / 2;
            }
            var page = new GeneratedCard
            {
                Id = id, Cost = cost, Name = PageName(random), Rarity = rank, Danger = danger,
                Range = PickRange(book, rank, cost, random),
                Artwork = Pick(random, Art[danger - 1]) + random.Next(1, 7),
                Budget = budget
            };
            int remaining = page.Budget - page.RangePoints;
            int minimumAttack = MinimumAttack[(int)rank];
            if (random.Next(4) != 0)
            {
                // Roll once per page, not per burn entry. Success adds burns to
                // the same weighted draw; it does not guarantee a burn.
                var pool = incinerationChance > 0 && random.NextDouble() < incinerationChance ? pagesWithBurns : pages;
                page.Effect = PickEffect(random, pool, remaining - minimumAttack, null, page, allowSingleton);
                remaining -= page.Effect?.Points ?? 0;
            }

            var rolls = new List<GeneratedDie>(4);
            int maxDice = page.Range == CardRange.FarArea ? 1 : page.Range == CardRange.FarAreaEach ? 3 : 4;
            // Reserve only an effect that can roll at this grade and range.
            // Hit and Win work even on a Guaranteed opening attack.
            int reserve = page.Effect != null ? 0 : abilities.Where(e => (e.When == Trigger.Hit || e.When == Trigger.Win)
                && e.FitsPage(page, remaining - minimumAttack)).Select(e => e.Points).DefaultIfEmpty().Min();
            while (rolls.Count < maxDice)
            {
                var previous = rolls.LastOrDefault();
                var pool = dice.Where(d => d.MinRarity <= rank && d.Points <= remaining - reserve &&
                    (danger >= 4 || d.Trait == DieTrait.Normal || d.Trait == DieTrait.Counter) &&
                    (previous != null || page.Effect?.When != Trigger.Lose || d.Trait != DieTrait.Guaranteed) &&
                    (!page.IsMass || d.Trait == DieTrait.Normal && d.Attack) &&
                    (previous == null ? IsOpeningDie(d) :
                    !d.Coin || (previous.Attack && !previous.Coin && previous.Trait != DieTrait.Counter))).ToList();
                if (pool.Count == 0) break;
                // Keep early challenges within reach of an unedited librarian deck.
                // A high-cost Guaranteed die should still be exceptional at high tiers.
                bool allowGuaranteed = random.Next(100) < 2 * danger;
                var balanced = pool.Where(d => d.Max <= maxRoll &&
                    (allowGuaranteed || d.Trait != DieTrait.Guaranteed)).ToList();
                if (balanced.Count > 0) pool = balanced;
                // Vary the share spent on a single roll; occasionally take the heaviest
                // available roll to avoid filling expensive pages with cheap dice.
                int target = page.Range == CardRange.FarArea ? remaining : remaining * random.Next(35, 101) / 100;
                int distance = pool.Min(d => Math.Abs(d.Points - target));
                var close = pool.Where(d => Math.Abs(d.Points - target) <= distance + 2).ToList();
                var die = WeightedPick(random, close, d => d.Weight).Copy();
                reserve = 0;
                remaining -= die.Points;
                if (die.Trait == DieTrait.Linked || page.Effect == null || random.Next(3) != 0)
                {
                    die.Effect = PickEffect(random, abilities, remaining, die, page);
                    remaining -= die.Effect?.Points ?? 0;
                }
                rolls.Add(die);
                if (die.Trait == DieTrait.Counter) break;
            }
            // Allow a guard or evade to lead without separating a coin from its basis.
            if (rolls.Count > 1 && !rolls[1].Attack && !rolls[1].Coin &&
                rolls[1].Trait != DieTrait.Counter && random.Next(2) == 0)
                rolls.Reverse(0, 2);
            page.Dice = rolls.ToArray();
            return page;
        }

        private static ExplorationEffect PickEffect(Random random, ExplorationEffect[] table, int points,
            GeneratedDie die, GeneratedCard page, bool allowSingleton = true)
        {
            var valid = table.Where(e => e.FitsPage(page, points) && (allowSingleton || e.Condition != EffectCondition.Singleton) &&
                (die == null || e.Fits(die))).ToList();
            return valid.Count == 0 ? null : WeightedPick(random, valid, e => e.Weight).Copy();
        }
    }
}
