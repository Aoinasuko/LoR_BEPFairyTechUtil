using System;
using System.Collections.Generic;
using System.IO;
using BEPFTU.Base;
using GameSave;

namespace BEPFTU.RuinaDuelPatch
{
    internal static partial class GeneratedPages
    {
        private sealed partial class Writer
        {
            internal void WriteEquipment(BookModel book)
            {
                if (pages == null) return;
                WriteFusion(book, Data);
                var donors = new SaveData(SaveDataType.List);
                foreach (var donor in pages.GetDonors(book))
                {
                    var row = new SaveData();
                    TrackBook(donor.Book.BookId);
                    WriteId(row, "book", donor.Book.BookId);
                    WriteFusion(donor.Book, row);
                    var skills = new SaveData(SaveDataType.List);
                    foreach (var skill in donor.Skills) AddSkill(skills, skill.id);
                    row.AddData("skills", skills);
                    donors.AddToList(row);
                }
                if (donors.GetListCount() > 0) Data.AddData("donors", donors);
            }

            private static void AddSkill(SaveData list, LorId id)
            {
                var entry = new SaveData();
                WriteId(entry, "skill", id);
                list.AddToList(entry);
            }

            private void WriteFusion(BookModel book, SaveData parent)
            {
                var fusion = pages.GetFusion(book);
                if (fusion == null) return;
                var row = new SaveData();
                TrackBook(fusion.Material);
                WriteId(row, "material", fusion.Material);
                row.AddData("name", new SaveData(fusion.Name ?? ""));
                row.AddData("forbidden", new SaveData(fusion.Forbidden ? 1 : 0));
                row.AddData("Hp", new SaveData(fusion.Hp));
                row.AddData("Break", new SaveData(fusion.Break));
                row.AddData("Resistance", new SaveData(fusion.Resistance));
                row.AddData("resist", new SaveData((int)fusion.ResistValue));
                var skills = new SaveData(SaveDataType.List);
                foreach (var skill in fusion.Passives) AddSkill(skills, skill);
                row.AddData("skills", skills);
                if (fusion.Legend != null)
                {
                    TrackCard(fusion.Legend.id);
                    WriteId(row, "legend", fusion.Legend.id);
                }
                parent.AddData("fusion", row);
            }
        }

        private sealed partial class Reader
        {
            private LorId LoreId(LorId id)
            {
                if (id.packageId?.StartsWith(Lore, StringComparison.Ordinal) != true) return id;
                string package = id.packageId.Substring(Lore.Length);
                if (package != Recipe && package != Exploration) return id;
                var page = Card(new LorId(package, id.id));
                return new LorId(Lore + page.workshopID, page._id);
            }

            internal void MapLore(SaveData book, SaveData slots)
            {
                // BookModel reads its own saved slots first. RuinaDuel then replaces
                // those with its portable list. The passive ID embeds the legacy page.
                var native = book.GetData("allpassiveList");
                if (native != null)
                    foreach (var slot in native)
                    foreach (var key in new[] { "passivecurrentid", "passiveprevid" })
                    {
                        var id = slot.GetData(key);
                        if (id == null) continue;
                        var old = LorId.LoadFromSaveData(id);
                        var mapped = LoreId(old);
                        if (mapped != old) slot.GetDictionarySelf()[key] = SaveId(mapped);
                    }
                if (slots == null) return;
                foreach (var slot in slots)
                foreach (var key in new[] { "cur", "org" })
                {
                    var package = slot.GetData(key + "Pkg")?.GetStringSelf();
                    if (package?.StartsWith(Lore, StringComparison.Ordinal) != true) continue;
                    var id = LoreId(new LorId(package, slot.GetInt(key + "Id")));
                    var fields = slot.GetDictionarySelf();
                    fields[key + "Pkg"] = new SaveData(id.packageId);
                    fields[key + "Id"] = new SaveData(id.id);
                    foreach (var suffix in new[] { "Def", "Sig", "Src" }) fields[key + suffix] = new SaveData("");
                }
            }

            internal void ReadEquipment(BookModel book)
            {
                var donors = data.GetData("donors");
                if (data.GetData("fusion") == null && donors == null) return;
                var pages = SparringPages.Current ??
                    throw new InvalidDataException("Enable PageAppend to restore key page fusions.");
                ReadFusion(pages, book, data);
                if (donors == null) return;
                if (donors.GetListCount() > 4) throw new InvalidDataException("Too many attribution donors.");
                var rows = new List<(BookModel, List<PassiveXmlInfo>)>();
                foreach (var row in donors)
                {
                    var id = BookId(ReadId(row, "book"));
                    var xml = Singleton<BookXmlList>.Instance.GetData(id, true);
                    if (xml == null || xml.isError || xml.id != id)
                        throw new InvalidDataException("Missing attribution donor: " + id);
                    var donor = new BookModel(xml);
                    ReadFusion(pages, donor, row);
                    var skills = new List<PassiveXmlInfo>();
                    foreach (var skill in SkillIds(row))
                    {
                        var passive = Singleton<PassiveXmlList>.Instance.GetData(skill);
                        if (passive == null || passive.id != skill)
                            throw new InvalidDataException("Missing extended passive: " + skill);
                        skills.Add(passive);
                    }
                    rows.Add((donor, skills));
                }
                pages.ApplyExtra(book, rows);
            }

            private static List<LorId> SkillIds(SaveData row)
            {
                var skills = row.GetData("skills");
                if (skills == null || skills.GetListCount() > 256)
                    throw new InvalidDataException("Invalid passive list.");
                var list = new List<LorId>();
                foreach (var entry in skills) list.Add(ReadId(entry, "skill"));
                return list;
            }

            private void ReadFusion(SparringPages pages, BookModel book, SaveData parent)
            {
                var row = parent.GetData("fusion");
                if (row == null) return;
                var fusion = new SparringFusion
                {
                    Material = BookId(ReadId(row, "material")), Name = row.GetString("name"),
                    Forbidden = row.GetInt("forbidden") != 0, Hp = row.GetInt("Hp"), Break = row.GetInt("Break"),
                    Resistance = row.GetInt("Resistance"), ResistValue = (AtkResist)row.GetInt("resist"),
                    Passives = SkillIds(row), Legend = row.GetData("legendId") == null ? null : Card(ReadId(row, "legend"))
                };
                // The provider checks the selected passives against both originals
                // and applies the fusion on a detached BookXmlInfo clone.
                pages.ApplyFusion(book, fusion);
            }
        }
    }
}
