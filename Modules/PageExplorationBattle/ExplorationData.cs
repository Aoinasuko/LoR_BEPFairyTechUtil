using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using BEPFTU.Base;

namespace BEPFTU.PageExplorationBattle
{
    // Deck entries are positive exploration IDs or negative IDs for Ruina's
    // reusable basic cards. Only generated, collectible pages consume storage.
    public sealed class KeyPage
    {
        public GeneratedBook Page;
        [XmlElement("Card")] public List<int> Deck = new List<int>();
    }

    public sealed class Librarian
    {
        [XmlIgnore] public SephirahType Floor;

        // Preserve the original names on disk. Extra floors (e.g. Da'at, 12)
        // have no enum member and a mod can also override Enum.ToString().
        [XmlAttribute("Floor")]
        public string SerializedFloor
        {
            get => Enum.GetName(typeof(SephirahType), Floor) ?? ((int)Floor).ToString(CultureInfo.InvariantCulture);
            set
            {
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                    Floor = (SephirahType)id;
                else if (!Enum.TryParse(value, out Floor) || Enum.GetName(typeof(SephirahType), Floor) != value)
                    throw new InvalidDataException("Invalid exploration floor: " + value);
            }
        }

        [XmlAttribute] public int Index;
        [XmlAttribute] public int Equipped;
        public KeyPage Default;
    }

    public sealed class CombatPage
    {
        public GeneratedCard Page;
        [XmlAttribute] public int Copies;
    }

    public sealed class DeckPreset
    {
        [XmlAttribute] public string Name;
        [XmlElement("Card")] public List<int> Cards = new List<int>();
    }

    [XmlRoot("Exploration")]
    public sealed class ExplorationData
    {
        internal const int Capacity = 1000;
        internal const int BossThreshold = 10;
        [XmlAttribute] public int Version;
        [XmlAttribute] public int Sequence;
        [XmlAttribute] public int PendingPoints;
        // An absent array in an older save starts all seven tiers at zero.
        [XmlArrayItem("Wins")] public int[] NormalWins = new int[7];
        [XmlElement("Librarian")] public List<Librarian> Roster = new List<Librarian>();
        [XmlElement("Book")] public List<KeyPage> Books = new List<KeyPage>();
        [XmlElement("Stock")] public List<CombatPage> Cards = new List<CombatPage>();
        [XmlElement("Preset")] public List<DeckPreset> Presets = new List<DeckPreset>();

        internal int NextId() => checked(++Sequence);
        internal int TotalCards => Cards.Sum(x => x.Copies);
        internal IEnumerable<KeyPage> AllBooks => Books.Concat(Roster.Select(x => x.Default));

        // If a floor mod is removed, its absent librarians must not reserve
        // equipment that can now be assigned to another floor. Keep their
        // starter pages and the contents of every collectible key page.
        internal void ReleaseMissingFloors(ISet<SephirahType> opened)
        {
            foreach (var row in Roster)
            {
                if (opened.Contains(row.Floor) || Enum.IsDefined(typeof(SephirahType), row.Floor)) continue;
                row.Equipped = 0;
                row.Default.Deck.RemoveAll(id => id > 0);
            }
        }

        internal int Wins(int danger) => NormalWins[danger - 1];
        internal bool BossReady(int danger) => Wins(danger) == BossThreshold;

        internal bool ConsumeBoss(GeneratedGuest leader)
        {
            int danger = leader.Book.Danger;
            if (!leader.IsBoss || !BossReady(danger)) return false;
            NormalWins[danger - 1] = 0;
            return true;
        }

        internal bool RecordVictory(GeneratedGuest leader)
        {
            int danger = leader.Book.Danger;
            if (leader.IsBoss || BossReady(danger)) return false;
            return ++NormalWins[danger - 1] == BossThreshold;
        }

        // Stage the exploration half of the move without altering the open
        // inventory. A key page releases its deck because total copies include it.
        internal ExplorationData AfterTransfer(KeyPage book, CombatPage stock)
        {
            var next = (ExplorationData)MemberwiseClone();
            if ((book == null) == (stock == null)) throw new ArgumentException("Select exactly one page.");
            if (book != null)
            {
                next.Books = new List<KeyPage>(Books);
                if (Roster.Any(x => x.Equipped == book.Page.Id) || !next.Books.Remove(book))
                    throw new InvalidOperationException("装備中のコアページは移せません。");
            }
            else
            {
                int index = Cards.IndexOf(stock);
                if (index < 0 || Loose()[stock.Page.Id] < 1)
                    throw new InvalidOperationException("デッキに入っているページは移せません。");
                next.Cards = new List<CombatPage>(Cards);
                if (stock.Copies > 1)
                    next.Cards[index] = new CombatPage { Page = stock.Page, Copies = stock.Copies - 1 };
                else
                {
                    next.Cards.RemoveAt(index);
                    next.Presets = Presets.Select(p => new DeckPreset {
                        Name = p.Name, Cards = p.Cards.FindAll(id => id != stock.Page.Id) }).ToList();
                }
            }
            return next;
        }

        internal Dictionary<int, int> Loose()
        {
            var remaining = Cards.ToDictionary(x => x.Page.Id, x => x.Copies);
            foreach (var book in AllBooks)
            {
                if (book.Deck.Count > 9) throw new InvalidDataException("Deck size exceeds 9.");
                foreach (int id in book.Deck)
                {
                    if (id < 0) continue;
                    if (!remaining.TryGetValue(id, out var count) || count <= 0)
                        throw new InvalidDataException("Unowned card in deck: " + id);
                    remaining[id] = count - 1;
                }
            }
            return remaining;
        }

        internal void Validate()
        {
            if (Version != 1 || Sequence < 0 || PendingPoints < 0 || Books.Count > Capacity ||
                NormalWins == null || NormalWins.Length != 7 || NormalWins.Any(x => x < 0 || x > BossThreshold) ||
                Cards.Any(x => x.Copies <= 0) || TotalCards > Capacity ||
                Presets.Count > UI.DeckListModel.LISTLENGTH || Presets.Any(x => x.Cards.Count > DeckModel.maxDeckCount))
                throw new InvalidDataException("Invalid exploration collection.");
            var ids = new HashSet<int>();
            foreach (int id in AllBooks.Select(x => x.Page.Id).Concat(Cards.Select(x => x.Page.Id)))
                if (id <= 0 || id > Sequence || !ids.Add(id))
                    throw new InvalidDataException("Invalid page ID: " + id);
            var available = new HashSet<int>(Books.Select(x => x.Page.Id));
            var positions = new HashSet<(SephirahType, int)>();
            foreach (var row in Roster)
                if (row.Index < 0 || row.Index >= 5 || !positions.Add((row.Floor, row.Index)) ||
                    (row.Equipped != 0 && !available.Remove(row.Equipped)))
                    throw new InvalidDataException("Invalid exploration equipment.");
            Loose();
        }

        internal int Award(IEnumerable<GeneratedGuest> guests, int danger, bool shop, out int missedBooks, out int missedCards)
        {
            int value = 0;
            missedBooks = missedCards = 0;
            int space = Capacity - TotalCards;
            foreach (var enemy in guests)
            {
                if (Books.Count < Capacity) Books.Add(new KeyPage { Page = enemy.Book });
                else missedBooks++;
                foreach (var group in enemy.Deck.GroupBy(id => id))
                {
                    var page = enemy.Cards.Single(x => x.Id == group.Key);
                    int count = group.Count();
                    value += count * ExplorationServices.BasePoints(page.Rarity);
                    int amount = Math.Min(space, count);
                    if (amount > 0) Cards.Add(new CombatPage { Page = page, Copies = amount });
                    space -= amount;
                    missedCards += count - amount;
                }
            }
            return shop ? checked(value * danger) : 0;
        }
    }
}
