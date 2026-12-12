using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using BEPFTU.Base;
using LOR_DiceSystem;

namespace BEPFTU.SimulationBattle
{
    internal sealed partial class FormationComposition
    {
        private const string Lore = "@" + Provider + ".lore.";

        internal static bool IsInscription(LorId id)
        {
            var pkg = id?.packageId;
            return pkg == Provider || pkg == Temporary ||
                (pkg != null && pkg.StartsWith("@", StringComparison.Ordinal) &&
                    (pkg.EndsWith(".pageappend", StringComparison.Ordinal) || pkg.StartsWith("@bep.pageappend.face/", StringComparison.Ordinal)));
        }

        internal static void CaptureTrialState(bool hasInscription, List<FieldInfo> fields, List<object> roots,
            List<string> omissions)
        {
            if (SparringPages.Current == null) return;
            foreach (var field in Pages.TrialFields(hasInscription))
            {
                if (fields.Contains(field)) continue;
                roots.Add(field.GetValue(null));
                fields.Add(field);
                string prefix = "MODの静的状態 " + field.DeclaringType.FullName + "." + field.Name + "（";
                omissions.RemoveAll(message => message.StartsWith(prefix, StringComparison.Ordinal));
            }
        }

        internal static void CopyExtra(BookModel source, BookModel destination) =>
            SparringPages.Current?.CopyExtra(source, destination);

        internal void WriteExtra(BookModel book, XmlElement bookData)
        {
            if (SparringPages.Current == null) return;
            WriteFusion(book, bookData);
            XmlElement extra = null;
            foreach (var donor in Pages.GetDonors(book))
            {
                if (extra == null)
                {
                    requireMod?.Invoke("BEPFTU.PageAppend");
                    extra = Child(bookData, "ExtendedAttribution");
                }
                var node = Child(extra, "Donor");
                WriteId(node, donor.Book.BookId);
                ReportPackage(donor.Book.BookId.packageId);
                WriteFusion(donor.Book, node);
                foreach (var skill in donor.Skills)
                {
                    FormationDependencies.TrackPassive(skill, ReportPackage);
                    WriteId(Child(node, "Passive"), skill.id);
                }
            }
        }

        internal void ReadExtra(BookModel book, XmlElement bookData)
        {
            var extra = bookData["ExtendedAttribution"];
            if (extra == null) return;
            requireMod?.Invoke("BEPFTU.PageAppend");
            var donors = new List<(BookModel Book, List<PassiveXmlInfo> Skills)>();
            foreach (var node in extra.ChildNodes.OfType<XmlElement>())
            {
                if (node.Name != "Donor" || donors.Count >= 4) throw new InvalidDataException("拡張帰属の供与元が不正です。");
                var donorId = ReadId(node);
                ReportPackage(donorId.packageId);
                var definition = Singleton<BookXmlList>.Instance.GetData(donorId);
                if (definition == null || definition.isError || definition.id != donorId)
                    throw new InvalidDataException("拡張帰属の供与元キーページがありません: " + donorId);
                var donor = new BookModel(definition);
                ReadFusion(donor, node);
                var skills = new List<PassiveXmlInfo>();
                foreach (var choice in node.ChildNodes.OfType<XmlElement>())
                {
                    if (choice.Name == "KeyFusion") continue;
                    if (choice.Name != "Passive" || skills.Count >= 256)
                        throw new InvalidDataException("拡張帰属のパッシブが不正です。");
                    var passiveId = ReadId(choice);
                    ReportPackage(passiveId.packageId);
                    var skill = Singleton<PassiveXmlList>.Instance.GetData(passiveId);
                    if (skill == null || skill.id != passiveId)
                        throw new InvalidDataException("拡張帰属のパッシブを復元できません: " + passiveId);
                    skills.Add(skill);
                }
                donors.Add((donor, skills));
            }
            Pages.ApplyExtra(book, donors);
        }

        internal void WriteFusion(BookModel book, XmlElement parent)
        {
            var fusion = SparringPages.Current?.GetFusion(book);
            if (fusion == null) return;
            requireMod?.Invoke("BEPFTU.PageAppend");
            var node = Child(parent, "KeyFusion");
            WriteId(Child(node, "Material"), fusion.Material);
            ReportPackage(fusion.Material.packageId);
            if (!string.IsNullOrEmpty(fusion.Name)) node.SetAttribute("name", fusion.Name);
            node.SetAttribute("forbidden", fusion.Forbidden ? "1" : "0");
            node.SetAttribute("hp", fusion.Hp.ToString(CultureInfo.InvariantCulture));
            node.SetAttribute("stagger", fusion.Break.ToString(CultureInfo.InvariantCulture));
            node.SetAttribute("slot", fusion.Resistance.ToString(CultureInfo.InvariantCulture));
            node.SetAttribute("resist", ((int)fusion.ResistValue).ToString(CultureInfo.InvariantCulture));
            foreach (var id in fusion.Passives)
            {
                WriteId(Child(node, "Passive"), id);
                FormationDependencies.TrackPassive(Singleton<PassiveXmlList>.Instance.GetData(id), ReportPackage);
            }
            if (fusion.Legend != null) WritePage(fusion.Legend, Child(node, "Legend"));
        }

        internal void ReadFusion(BookModel book, XmlElement parent)
        {
            var node = parent["KeyFusion"];
            if (node == null) return;
            requireMod?.Invoke("BEPFTU.PageAppend");
            if (parent.SelectNodes("KeyFusion").Count != 1 || node.SelectNodes("Material").Count != 1 ||
                node.SelectNodes("Legend").Count > 1 || node.SelectNodes("Passive").Count > 256)
                throw new InvalidDataException("キーページ合成の素材またはパッシブが不正です。");
            var fusion = new SparringFusion
            {
                Material = ReadId(node["Material"]), Name = node.GetAttribute("name"), Forbidden = Flag(node, "forbidden"),
                Hp = Number(node, "hp"), Break = Number(node, "stagger"), Resistance = Number(node, "slot"),
                ResistValue = (AtkResist)Number(node, "resist"), Passives = new List<LorId>()
            };
            ReportPackage(fusion.Material.packageId);
            foreach (XmlElement passive in node.SelectNodes("Passive"))
            {
                var id = ReadId(passive);
                ReportPackage(id.packageId);
                fusion.Passives.Add(id);
            }
            var legend = node["Legend"];
            if (legend != null) fusion.Legend = ReadPage(legend, ReadId(legend));
            Pages.ApplyFusion(book, fusion);
        }

        // A legacy passive embeds its source card's package and numeric ID. Resolve the
        // sender's recipe to the same guest-only page already used by the key page.
        internal LorId ResolvePassiveId(LorId id)
        {
            if (id.packageId?.StartsWith(Lore, StringComparison.Ordinal) != true) return id;
            var source = new LorId(id.packageId.Substring(Lore.Length), id.id);
            if (source.packageId == Temporary) throw new InvalidDataException("戦闘専用IDはインポートできません: " + id);
            if (source.packageId != Provider) return id;
            if (!resolved.TryGetValue(source.id, out var page))
                throw new InvalidDataException("伝承の合成レシピがありません: " + source);
            return new LorId(Lore + page.id.packageId, page.id.id);
        }
    }
}
