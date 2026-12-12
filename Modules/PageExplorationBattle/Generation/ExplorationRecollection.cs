using System.Collections.Generic;
using System.IO;
using BEPKeywordSet;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    // The exploration library and the campaign can own the same print. Keep
    // ExtraKeyword's registration until the last catalog releases that ID,
    // including when a transfer is rolled back or the last loose copy is sold.
    internal sealed class ExplorationCardCatalog
    {
        private static readonly Dictionary<int, (int Wait, int Cost, string Burn, int Count)> Owners =
            new Dictionary<int, (int Wait, int Cost, string Burn, int Count)>();
        private readonly Dictionary<int, DiceCardXmlInfo> cards = new Dictionary<int, DiceCardXmlInfo>();

        internal int Count => cards.Count;
        internal IEnumerable<int> Keys => cards.Keys;
        internal DiceCardXmlInfo this[int id] => cards[id];
        internal bool ContainsKey(int id) => cards.ContainsKey(id);
        internal bool TryGetValue(int id, out DiceCardXmlInfo card) => cards.TryGetValue(id, out card);

        internal void Add(GeneratedCard page)
        {
            int wait = page.Effect?.Recollection ?? 0;
            int cost = page.Effect?.Incineration ?? -1;
            if (page.Id < 0 || wait < 0 || cost < -1 || (cost >= 0) != (page.Effect?.When == Trigger.Incinerate))
                throw new InvalidDataException("Invalid exploration page keywords: " + page.Id);
            string burn = cost >= 0 ? page.Effect.Script(true) : null;
            Owners.TryGetValue(page.Id, out var previous);
            if (previous.Count > 0 && (previous.Wait != wait || previous.Cost != cost || previous.Burn != burn))
                throw new InvalidDataException("Conflicting exploration page keywords: " + page.Id);

            var card = page.ToXml();
            cards.Add(page.Id, card);
            if (previous.Count == 0 && (wait > 0 || burn != null))
            {
                // Keep the burn script out of normal page use and OnDiscard.
                // Inscription inherits the registered scripts and sums both costs.
                var incineration = burn == null ? null : new Page_Keywords.Incineration_Definition(cost, new[] { burn });
                Page_Keywords.ConfigureGeneratedFace(card.id, wait, null, incineration);
            }
            Owners[page.Id] = (wait, cost, burn, previous.Count + 1);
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
                Owners[id] = (owner.Wait, owner.Cost, owner.Burn, owner.Count - 1);
                return;
            }
            Owners.Remove(id);
            if (owner.Wait > 0 || owner.Burn != null)
                Page_Keywords.SetGeneratedPageKeywords(new LorId(ExplorationGenerator.PackageId, id), 0, null);
        }

        // Inventory search reads the page's ordinary ability script, which is
        // empty for manual burns. Preserve the native range and exhaust text.
        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityDesc), typeof(DiceCardXmlInfo))]
        private static class BurnDescription
        {
            [HarmonyBefore("bep.fairytechutil.pageappend", "bep.fairytechutil.extrakeyword")]
            private static void Postfix(DiceCardXmlInfo card, List<string> __result)
            {
                if (card.workshopID == ExplorationGenerator.PackageId && string.IsNullOrEmpty(card.Script) &&
                    !string.IsNullOrEmpty(card.ScriptDesc) && Page_Keywords.HasIncineration(card.id))
                    __result.Add(card.ScriptDesc);
            }
        }
    }
}
