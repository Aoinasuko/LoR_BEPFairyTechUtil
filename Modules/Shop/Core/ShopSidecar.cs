using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using GameSave;

namespace BEPLibraryShop
{
    internal static class ShopSidecar
    {
        private const long MaxSize = 64 * 1024 * 1024;

        internal static string Write(int slot, SaveData data) => WriteTo(BEPFTU.Base.ModPaths.SaveFolder("Shop"), slot, data);
        internal static SaveData Read(string revision) => ReadFrom(BEPFTU.Base.ModPaths.SaveFolder("Shop"), revision);

        private static string WriteTo(string directory, int slot, SaveData data)
        {
            byte[] bytes = Encode(data);
            string digest;
            using (var stream = new MemoryStream(bytes, false)) digest = Digest(stream);
            string slotId = slot.ToString(CultureInfo.InvariantCulture);
            string folder = Path.Combine(directory, "slot-" + slotId);
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, digest);
            Publish(path + ".xml", bytes, digest);
            Publish(path + ".bak", bytes, digest);
            return "1." + slotId + "." + digest;
        }

        private static SaveData ReadFrom(string directory, string revision)
        {
            var parts = (revision ?? "").Split('.');
            if (parts.Length != 3 || parts[0] != "1" ||
                !int.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int slot) ||
                parts[1] != slot.ToString(CultureInfo.InvariantCulture) || parts[2].Length != 64 ||
                !parts[2].All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                throw new InvalidDataException("Invalid LibraryShop save revision.");
            string digest = parts[2];
            string path = Path.Combine(directory, "slot-" + parts[1], digest);
            try { return ReadVerified(path + ".xml", digest); }
            catch (Exception primary) when (IsReadError(primary))
            {
                try { return ReadVerified(path + ".bak", digest); }
                catch (Exception backup) when (IsReadError(backup))
                {
                    throw new InvalidDataException("Could not read LibraryShop revision " + revision,
                        new AggregateException(primary, backup));
                }
            }
        }

        private static bool IsReadError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException ||
            ex is InvalidDataException || ex is XmlException;

        private static string Digest(Stream stream)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static bool Matches(string path, string digest)
        {
            if (!File.Exists(path)) return false;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                return stream.Length <= MaxSize && Digest(stream) == digest;
        }

        private static void Publish(string path, byte[] bytes, string digest)
        {
            if (Matches(path, digest)) return;
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                    stream.Position = 0;
                    if (Digest(stream) != digest) throw new IOException("LibraryShop snapshot verification failed.");
                }
                try { File.Move(temporary, path); }
                catch (IOException) when (File.Exists(path))
                {
                    // Another writer may already have published the same snapshot.
                    // An existing damaged copy can be repaired using the contents named by its hash.
                    if (!Matches(path, digest)) File.Replace(temporary, path, null);
                }
            }
            finally { File.Delete(temporary); }
        }

        private static IEnumerable<SaveData> Rows(SaveData list)
        {
            foreach (SaveData row in list) yield return row;
        }

        private static byte[] Encode(SaveData data)
        {
            using (var stream = new MemoryStream())
            {
                var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), NewLineHandling = NewLineHandling.Entitize };
                using (var writer = XmlWriter.Create(stream, settings))
                {
                    var sold = data.GetData("soldBattlePages");
                    bool hasSales = sold != null && sold.GetListCount() > 0;
                    var purchases = data.GetData("offerPurchases");
                    bool hasPurchases = purchases != null && purchases.GetListCount() > 0;
                    writer.WriteStartElement("LibraryShop");
                    writer.WriteAttributeString("version", hasPurchases ? "3" : hasSales ? "2" : "1");
                    writer.WriteAttributeString("points", XmlConvert.ToString(data.GetInt("points")));
                    WriteCounts(writer, "Owned", data.GetData("owned"));
                    foreach (var row in Rows(data.GetData("slots")).OrderBy(r => r.GetString("book"), StringComparer.Ordinal))
                    {
                        writer.WriteStartElement("Equipped");
                        writer.WriteAttributeString("book", row.GetString("book"));
                        WriteId(writer, row);
                        writer.WriteEndElement();
                    }
                    if (hasSales)
                    {
                        foreach (var row in SortedById(sold))
                        {
                            writer.WriteStartElement("SoldBattlePage");
                            WriteId(writer, row);
                            writer.WriteEndElement();
                        }
                    }
                    if (hasPurchases) WriteCounts(writer, "OfferPurchase", purchases);
                    writer.WriteEndElement();
                }
                if (stream.Length > MaxSize) throw new InvalidDataException("LibraryShop snapshot is too large.");
                return stream.ToArray();
            }
        }

        private static void WriteId(XmlWriter writer, SaveData row)
        {
            writer.WriteAttributeString("package", row.GetString("package"));
            writer.WriteAttributeString("id", XmlConvert.ToString(row.GetInt("id")));
        }

        private static IEnumerable<SaveData> SortedById(SaveData list) =>
            Rows(list).OrderBy(r => r.GetString("package"), StringComparer.Ordinal).ThenBy(r => r.GetInt("id"));

        private static void WriteCounts(XmlWriter writer, string element, SaveData list)
        {
            foreach (var row in SortedById(list))
            {
                writer.WriteStartElement(element);
                WriteId(writer, row);
                writer.WriteAttributeString("count", XmlConvert.ToString(row.GetInt("count")));
                writer.WriteEndElement();
            }
        }

        private static SaveData ReadVerified(string path, string digest)
        {
            var document = new XmlDocument { XmlResolver = null };
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                if (stream.Length > MaxSize || Digest(stream) != digest)
                    throw new InvalidDataException("LibraryShop snapshot checksum mismatch.");
                stream.Position = 0;
                var settings = new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit,
                    MaxCharactersInDocument = MaxSize };
                using (var reader = XmlReader.Create(stream, settings)) document.Load(reader);
            }
            var root = document.DocumentElement;
            string version = root?.GetAttribute("version");
            if (root == null || root.Name != "LibraryShop" || root.NamespaceURI.Length != 0 ||
                (version != "1" && version != "2" && version != "3"))
                throw new InvalidDataException("Unsupported LibraryShop snapshot format.");
            var result = new SaveData();
            result.AddData("points", new SaveData(Number(root, "points", 0)));
            var owned = new SaveData(SaveDataType.List);
            var slots = new SaveData(SaveDataType.List);
            var sold = new SaveData(SaveDataType.List);
            var purchases = new SaveData(SaveDataType.List);
            foreach (var entry in root.ChildNodes.OfType<XmlElement>())
            {
                if (!entry.HasAttribute("package") || entry.NamespaceURI.Length != 0 || entry.HasChildNodes)
                    throw new InvalidDataException("Invalid page entry.");
                var row = new SaveData();
                row.AddData("package", new SaveData(entry.GetAttribute("package")));
                row.AddData("id", new SaveData(Number(entry, "id", 0)));
                if (entry.Name == "Owned" || (version == "3" && entry.Name == "OfferPurchase"))
                {
                    row.AddData("count", new SaveData(Number(entry, "count", 1)));
                    if (entry.Name == "Owned") owned.AddToList(row);
                    else purchases.AddToList(row);
                }
                else if (entry.Name == "Equipped" && entry.GetAttribute("book").Length > 0)
                {
                    row.AddData("book", new SaveData(entry.GetAttribute("book")));
                    slots.AddToList(row);
                }
                else if (version != "1" && entry.Name == "SoldBattlePage") sold.AddToList(row);
                else throw new InvalidDataException("Invalid LibraryShop snapshot entry.");
            }
            result.AddData("owned", owned);
            result.AddData("slots", slots);
            result.AddData("soldBattlePages", sold);
            result.AddData("offerPurchases", purchases);
            return result;
        }

        private static int Number(XmlElement element, string attribute, int minimum)
        {
            if (!int.TryParse(element.GetAttribute(attribute), NumberStyles.None, CultureInfo.InvariantCulture,
                out int value) || value < minimum)
                throw new InvalidDataException("Invalid LibraryShop snapshot " + attribute + ".");
            return value;
        }
    }
}
