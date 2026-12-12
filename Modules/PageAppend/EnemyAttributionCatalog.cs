using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

namespace BEPPageAppend
{
    internal static class EnemyAttributionCatalog
    {
        private static readonly Dictionary<LorId, List<PassiveXmlInfo>> ByEnemy = new Dictionary<LorId, List<PassiveXmlInfo>>();

        internal static void Clear() => ByEnemy.Clear();

        internal static void Register(XmlElement enemy, string host, HashSet<string> enabled)
        {
            if (!EnemyContentXml.RequirementsMet(enemy, enabled)) return;
            var id = EnemyContentXml.ReadId(enemy, enemy.GetAttribute("id"), host, enabled);
            if (Singleton<EnemyUnitClassInfoList>.Instance.GetData(id) == null)
                throw new InvalidDataException("Enemy unit not found: " + id);
            if (ByEnemy.ContainsKey(id)) throw new InvalidDataException("Duplicate enemy attribution: " + id);

            var donors = new HashSet<LorId>();
            var passives = new List<PassiveXmlInfo>();
            foreach (var donor in enemy.ChildNodes.OfType<XmlElement>())
            {
                if (donor.Name == "Requires") continue;
                if (donor.Name != "Donor") throw new InvalidDataException("Expected <Donor> in <Enemy>.");
                var donorId = EnemyContentXml.ReadId(donor, donor.GetAttribute("id"), host, enabled);
                if (!donors.Add(donorId)) throw new InvalidDataException("Duplicate donor Key Page: " + donorId);
                if (donors.Count > AttributionDraft.DonorLimit) throw new InvalidDataException("Too many donor Key Pages.");
                var book = Singleton<BookXmlList>.Instance.GetData(donorId);
                if (book == null || book.isError) throw new InvalidDataException("Donor Key Page not found: " + donorId);
                int before = passives.Count;
                foreach (var item in donor.ChildNodes.OfType<XmlElement>())
                {
                    if (item.Name != "Passive") throw new InvalidDataException("Expected <Passive> in <Donor>.");
                    var passiveId = EnemyContentXml.ReadId(item, item.InnerText, donorId.packageId, enabled);
                    var passive = Singleton<PassiveXmlList>.Instance.GetData(passiveId);
                    if (!book.EquipEffect.PassiveList.Contains(passiveId) || !AttributionDraft.CanTransfer(passive))
                        throw new InvalidDataException("Passive " + passiveId + " cannot be attributed from " + donorId);
                    if (passives.Any(p => AttributionDraft.Conflicts(p, passive)))
                        throw new InvalidDataException("Duplicate or conflicting passive: " + passiveId);
                    passives.Add(passive);
                }
                if (passives.Count == before) throw new InvalidDataException("A donor needs at least one passive.");
            }
            if (passives.Count == 0) throw new InvalidDataException("An enemy attribution needs a donor.");
            if (passives.Sum(p => (long)p.cost) > AttributionDraft.CostLimit)
                throw new InvalidDataException("The total passive cost exceeds " + AttributionDraft.CostLimit + ".");
            ByEnemy.Add(id, passives);
        }

        internal static List<PassiveXmlInfo> ForUnit(LorId enemy, BookModel book)
        {
            if (ExtendedAttribution.TryGetDetached(book, out var detached)) return detached;
            var result = new List<PassiveXmlInfo>();
            if (enemy == null || enemy.IsNone() || book?.ClassInfo == null) return result;
            EnemyContentXml.EnsureLoaded();
            if (!ByEnemy.TryGetValue(enemy, out var selected)) return result;
            // One guest can roll different Key Pages. Compare with the actual equipped
            // passives, without mutating that book or suppressing a different guest's skills.
            var slots = book.GetPassiveModelList();
            var native = slots.Count == 0 ? book.ClassInfo.EquipEffect.PassiveList.Select(id => Singleton<PassiveXmlList>.Instance.GetData(id))
                : slots.Select(slot => slot.originData?.currentpassive);
            foreach (var skill in selected)
                if (!native.Any(p => AttributionDraft.Conflicts(p, skill))) result.Add(skill);
            return result;
        }
    }
}
