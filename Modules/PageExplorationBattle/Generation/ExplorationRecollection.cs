using System.Collections.Generic;
using System.IO;
using BEPKeywordSet;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    // The exploration library and the campaign can own the same print. Keep
    // ExtraKeyword's registration until the last catalog releases that ID,
    // including when a transfer is rolled back or the last loose copy is sold.
    internal sealed class ExplorationCardCatalog
    {
        private static readonly Dictionary<int, (int Wait, int Count)> Owners =
            new Dictionary<int, (int Wait, int Count)>();
        private readonly Dictionary<int, DiceCardXmlInfo> cards = new Dictionary<int, DiceCardXmlInfo>();

        internal int Count => cards.Count;
        internal IEnumerable<int> Keys => cards.Keys;
        internal DiceCardXmlInfo this[int id] => cards[id];
        internal bool ContainsKey(int id) => cards.ContainsKey(id);
        internal bool TryGetValue(int id, out DiceCardXmlInfo card) => cards.TryGetValue(id, out card);

        internal void Add(GeneratedCard page)
        {
            int wait = page.Effect?.Recollection ?? 0;
            Owners.TryGetValue(page.Id, out var previous);
            if (page.Id < 0 || wait < 0 || (previous.Count > 0 && previous.Wait != wait))
                throw new InvalidDataException("Invalid or conflicting exploration page wait: " + page.Id);

            var card = page.ToXml();
            cards.Add(page.Id, card);
            // Register the physical page. ExtraKeyword applies wait modifiers,
            // handles the return to hand, and sums the waits of recipe sources.
            if (wait > 0 && previous.Count == 0)
                Page_Keywords.SetGeneratedPageKeywords(card.id, wait, null);
            Owners[page.Id] = (wait, previous.Count + 1);
        }

        internal bool Remove(int id)
        {
            if (!cards.Remove(id)) return false;
            Release(id);
            return true;
        }

        internal void Clear()
        {
            foreach (var id in cards.Keys) Release(id);
            cards.Clear();
        }

        private static void Release(int id)
        {
            var owner = Owners[id];
            if (owner.Count > 1)
            {
                Owners[id] = (owner.Wait, owner.Count - 1);
                return;
            }
            Owners.Remove(id);
            if (owner.Wait > 0) Page_Keywords.SetGeneratedPageKeywords(new LorId(ExplorationGenerator.PackageId, id), 0, null);
        }
    }
}
