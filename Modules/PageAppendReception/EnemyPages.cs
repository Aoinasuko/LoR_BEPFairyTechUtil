using System;
using System.Collections.Generic;
using System.Linq;
using LOR_DiceSystem;
using BEPPageAppend;

namespace InscribedReceptions
{
    internal static class EnemyPages
    {
        private static List<DiceCardXmlInfo> playerPages = new List<DiceCardXmlInfo>();

        private static bool UsableInRandomDeck(DiceCardXmlInfo card) =>
            card != null && !card.isError && card.Spec != null && card.Spec.Cost >= 0 && card.Spec.Cost <= 3 &&
            (card.Spec.Ranged == CardRange.Near || card.Spec.Ranged == CardRange.Far) &&
            card.optionList != null && card.optionList.All(o => o == CardOption.Basic || o == CardOption.ExhaustOnUse) &&
            card.DiceBehaviourList != null && card.DiceBehaviourList.Count > 0 && string.IsNullOrEmpty(card.MapChange) &&
            string.IsNullOrEmpty(card.SkinChange);

        internal static List<DiceCardXmlInfo> EligibleCards()
        {
            var catalog = ItemXmlDataList.instance.GetCardList();
            playerPages = PageInscriptionApi.GetCreatedPages().Where(UsableInRandomDeck).ToList();
            var obtainable = new HashSet<LorId>(Singleton<DropBookXmlList>.Instance.GetList()
                .Where(book => book.id.IsBasic()).SelectMany(book => book.DropItemList)
                .Where(drop => drop.itemType == DropItemType.Card).Select(drop => drop.id));
            // Random enemies have an ordinary humanoid book and need generally usable pages.
            return catalog.Where(c => UsableInRandomDeck(c) && obtainable.Contains(c.id) && c.category == BookCategory.None &&
                !c.optionList.Contains(CardOption.Basic)).ToList();
        }

        internal static DiceCardXmlInfo RandomCard(Random random, List<DiceCardXmlInfo> pool)
        {
            if (pool == null || pool.Count == 0) throw new ArgumentException("Empty enemy page pool.", nameof(pool));
            var basis = pool[random.Next(pool.Count)];
            if (playerPages.Count > 0 && random.Next(4) == 0)
            {
                var affordable = playerPages.Where(c => c.Spec.Cost <= basis.Spec.Cost).ToList();
                if (affordable.Count > 0)
                    return PageInscriptionApi.CopyTemporary(Entry.PackageId, affordable[random.Next(affordable.Count)]);
            }
            var materials = pool.Where(c => c.Spec.Cost <= basis.Spec.Cost).ToList();
            var distinct = materials.Where(c => c.id != basis.id).ToList();
            if (distinct.Count > 0) materials = distinct;
            var material = materials[random.Next(materials.Count)];
            var effects = Enumerable.Range(0, material.DiceBehaviourList.Count)
                .Where(i => !string.IsNullOrEmpty(material.DiceBehaviourList[i].Script)).ToList();
            // A donor without a page script still contributes a die or a die effect.
            if (!string.IsNullOrEmpty(material.Script) && random.Next(3) == 0)
                return PageInscriptionApi.CreateTemporary(Entry.PackageId, basis, material);
            bool append = effects.Count > 0 && random.Next(2) == 0;
            int donor = append ? effects[random.Next(effects.Count)] : random.Next(material.DiceBehaviourList.Count);
            return PageInscriptionApi.CreateTemporary(Entry.PackageId, basis, material,
                random.Next(basis.DiceBehaviourList.Count), donor, append);
        }

        internal static void Release(IEnumerable<DiceCardXmlInfo> cards)
        {
            PageInscriptionApi.ReleaseTemporary(Entry.PackageId, cards);
        }

        internal static void Clear()
        {
            PageInscriptionApi.ClearTemporary(Entry.PackageId);
            playerPages.Clear();
        }
    }
}
