using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Xml;

namespace BEPFTU.CustomBattleSymbol
{
    // Save slots and backups refer to immutable revisions. An interrupted native
    // write cannot replace the acquisition data belonging to an older roster.
    internal sealed class SymbolArchive
    {
        private const int MaxBytes = 16 * 1024 * 1024;
        internal readonly HashSet<LorId> Unlocks = new HashSet<LorId>();
        internal readonly Dictionary<(string Floor, int Index), List<SavedSymbol>> Units =
            new Dictionary<(string, int), List<SavedSymbol>>();

        private static string Digest(byte[] data)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        private byte[] Encode()
        {
            using (var stream = new MemoryStream())
            {
                using (var xml = XmlWriter.Create(stream, new XmlWriterSettings { Indent = true }))
                {
                    xml.WriteStartElement("BattleSymbols");
                    xml.WriteAttributeString("version", Unlocks.Count == 0 ? "1" : "2");
                    foreach (var id in Unlocks.OrderBy(x => x.packageId, StringComparer.Ordinal).ThenBy(x => x.id))
                    {
                        xml.WriteStartElement("Unlock");
                        xml.WriteAttributeString("package", id.packageId);
                        xml.WriteAttributeString("id", XmlConvert.ToString(id.id));
                        xml.WriteEndElement();
                    }
                    foreach (var pair in Units.OrderBy(x => x.Key.Floor, StringComparer.Ordinal).ThenBy(x => x.Key.Index))
                    {
                        xml.WriteStartElement("Unit");
                        xml.WriteAttributeString("floor", pair.Key.Floor);
                        xml.WriteAttributeString("index", XmlConvert.ToString(pair.Key.Index));
                        foreach (var row in pair.Value.OrderBy(x => x.Id.packageId, StringComparer.Ordinal).ThenBy(x => x.Id.id))
                        {
                            xml.WriteStartElement("Symbol");
                            xml.WriteAttributeString("package", row.Id.packageId);
                            xml.WriteAttributeString("id", XmlConvert.ToString(row.Id.id));
                            xml.WriteAttributeString("position", row.Position.ToString());
                            xml.WriteAttributeString("equipped", XmlConvert.ToString(row.Equipped));
                            xml.WriteAttributeString("visible", XmlConvert.ToString(row.Visible));
                            xml.WriteAttributeString("fallback", XmlConvert.ToString(row.Fallback));
                            xml.WriteEndElement();
                        }
                        xml.WriteEndElement();
                    }
                    xml.WriteEndElement();
                }
                return stream.ToArray();
            }
        }

        internal string Write(string folder)
        {
            var bytes = Encode();
            if (bytes.Length > MaxBytes) throw new InvalidDataException("Oversized battle symbol save.");
            var digest = Digest(bytes);
            var path = Path.Combine(folder, digest + ".xml");
            if (!File.Exists(path))
            {
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush(true);
                    }
                    File.Move(temp, path);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            if (new FileInfo(path).Length != bytes.Length || Digest(File.ReadAllBytes(path)) != digest)
                throw new IOException("Battle symbol save verification failed.");
            return digest;
        }

        internal static SymbolArchive Read(string folder, string digest)
        {
            if (digest == null || digest.Length != 64 || !digest.All(Uri.IsHexDigit))
                throw new InvalidDataException("Invalid battle symbol revision.");
            var path = Path.Combine(folder, digest + ".xml");
            if (new FileInfo(path).Length > MaxBytes) throw new InvalidDataException("Oversized battle symbol save.");
            byte[] bytes = File.ReadAllBytes(path);
            if (Digest(bytes) != digest) throw new InvalidDataException("Damaged battle symbol save.");
            var doc = new XmlDocument { XmlResolver = null };
            using (var stream = new MemoryStream(bytes, false))
            using (var xml = XmlReader.Create(stream, new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit }))
                doc.Load(xml);
            var top = doc.DocumentElement;
            string version = top?.GetAttribute("version");
            if (top?.Name != "BattleSymbols" || (version != "1" && version != "2"))
                throw new InvalidDataException("Unrecognized battle symbol save.");
            var archive = new SymbolArchive();
            foreach (XmlElement unit in top.SelectNodes("*"))
            {
                if (version == "2" && unit.Name == "Unlock")
                {
                    var id = new LorId(unit.GetAttribute("package"), XmlConvert.ToInt32(unit.GetAttribute("id")));
                    if (id.id <= 0 || string.IsNullOrWhiteSpace(id.packageId) || !archive.Unlocks.Add(id))
                        throw new InvalidDataException("Invalid or duplicate library unlock.");
                    continue;
                }
                string floor = unit.GetAttribute("floor");
                int index = XmlConvert.ToInt32(unit.GetAttribute("index"));
                if (unit.Name != "Unit" || string.IsNullOrEmpty(floor) || index < 0)
                    throw new InvalidDataException("Invalid battle symbol owner.");
                var rows = new List<SavedSymbol>();
                archive.Units.Add((floor, index), rows);
                var owned = new HashSet<LorId>();
                foreach (XmlElement item in unit.SelectNodes("*"))
                {
                    var row = new SavedSymbol
                    {
                        Id = new LorId(item.GetAttribute("package"), XmlConvert.ToInt32(item.GetAttribute("id"))),
                        Position = (GiftPosition)Enum.Parse(typeof(GiftPosition), item.GetAttribute("position")),
                        Equipped = XmlConvert.ToBoolean(item.GetAttribute("equipped")),
                        Visible = XmlConvert.ToBoolean(item.GetAttribute("visible")),
                        Fallback = XmlConvert.ToInt32(item.GetAttribute("fallback"))
                    };
                    if (item.Name != "Symbol" || !item.HasAttribute("package") || row.Fallback < 0 || !owned.Add(row.Id))
                        throw new InvalidDataException("Invalid or duplicate battle symbol.");
                    rows.Add(row);
                }
            }
            return archive;
        }
    }
}
