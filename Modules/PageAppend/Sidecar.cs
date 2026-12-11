using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using GameSave;

namespace BEPPageAppend
{
    internal static class Sidecar
    {
        // The main save only remembers the original slot and the exact snapshot digest.
        // Never substitute another revision, even when restoring an older game backup.
        internal static string Write(int slot, SaveData payload)
        {
            return WriteTo(BEPFTU.Base.ModPaths.SaveFolder("PageAppend"), slot, payload);
        }

        internal static SaveData Read(string token)
        {
            return ReadFrom(BEPFTU.Base.ModPaths.SaveFolder("PageAppend"), token);
        }

        private const long MaxXmlSize = 64 * 1024 * 1024;

        private static string WriteTo(string saveDirectory, int slot, SaveData payload)
        {
            var trace = CreationSaveLog.Attempt;
            trace?.Stage("save.encodeSidecar", typeof(Sidecar), nameof(Encode));
            if (payload == null || payload.GetDataType() != SaveDataType.Dictionary)
                throw new InvalidDataException(L10n.Get("CoreInvalidSaveFormat"));
            byte[] bytes = Encode(payload);
            string digest;
            using (var stream = new MemoryStream(bytes, false)) digest = Digest(stream);
            string slotName = slot.ToString(CultureInfo.InvariantCulture);
            string directory = Path.Combine(saveDirectory, "slot-" + slotName);
            trace?.Stage("save.createSidecarDirectory", typeof(Sidecar), nameof(WriteTo));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, digest);
            trace?.Stage("save.publishSidecar", typeof(Sidecar), nameof(Publish));
            Publish(path + ".xml", bytes, digest);
            trace?.Stage("save.publishSidecarBackup", typeof(Sidecar), nameof(Publish));
            Publish(path + ".bak", bytes, digest);
            return "1." + slotName + "." + digest;
        }

        private static SaveData ReadFrom(string saveDirectory, string token)
        {
            var parts = (token ?? "").Split('.');
            int slot;
            if (parts.Length != 3 || parts[0] != "1" ||
                !int.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out slot) ||
                parts[1] != slot.ToString(CultureInfo.InvariantCulture) || parts[2].Length != 64 ||
                !parts[2].All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                throw new InvalidDataException(L10n.Get("CoreUnknownRevision"));
            var path = Path.Combine(saveDirectory, "slot-" + parts[1], parts[2]);
            try { return ReadVerified(path + ".xml", parts[2]); }
            catch (Exception primary) when (IsFileError(primary))
            {
                try { return ReadVerified(path + ".bak", parts[2]); }
                catch (Exception backup) when (IsFileError(backup))
                {
                    throw new InvalidDataException(L10n.Format("CoreReadRevisionFailed", path),
                        new AggregateException(primary, backup));
                }
            }
        }

        private static bool IsFileError(Exception e)
        {
            return e is IOException || e is InvalidDataException || e is UnauthorizedAccessException ||
                e is XmlException || e is FormatException || e is OverflowException;
        }

        private static string Digest(Stream stream)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static bool Matches(string path, string digest)
        {
            if (!File.Exists(path)) return false;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                return stream.Length <= MaxXmlSize && Digest(stream) == digest;
        }

        private static void Publish(string path, byte[] bytes, string digest)
        {
            if (Matches(path, digest)) return;
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            Exception writeFailure = null;
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                    stream.Position = 0;
                    if (Digest(stream) != digest) throw new IOException(L10n.Get("CoreWriteUnverified"));
                }
                // The source and destination are on the same volume. Repairing an existing
                // corrupt copy is safe because its filename identifies the exact expected bytes.
                try { File.Move(temporary, path); }
                catch (IOException) when (File.Exists(path))
                {
                    // Another process can publish this same revision while we are flushing.
                    if (!Matches(path, digest))
                    {
                        try { File.Replace(temporary, path, null); }
                        catch (IOException) when (Matches(path, digest)) { }
                    }
                }
            }
            catch (Exception ex)
            {
                writeFailure = ex;
                throw;
            }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch (Exception cleanupFailure) when (writeFailure != null)
                {
                    throw new AggregateException(writeFailure, cleanupFailure);
                }
            }
        }

        private static SaveData ReadVerified(string path, string digest)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                if (stream.Length > MaxXmlSize || Digest(stream) != digest)
                    throw new InvalidDataException(L10n.Get("CoreVerificationFailed"));
                stream.Position = 0;
                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    MaxCharactersInDocument = MaxXmlSize
                };
                using (var reader = XmlReader.Create(stream, settings))
                {
                    var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
                    document.Load(reader);
                    var root = document.DocumentElement;
                    if (root == null || root.Name != "PageAppend" || root.NamespaceURI.Length != 0 || root.GetAttribute("version") != "1")
                        throw new InvalidDataException(L10n.Get("CoreUnsupportedRevision"));
                    var map = root["map", string.Empty];
                    if (map == null || root.ChildNodes.OfType<XmlElement>().Skip(1).Any())
                        throw new InvalidDataException(L10n.Get("CoreInvalidContents"));
                    return Decode(map, 0);
                }
            }
        }

        // Legacy fusion rows lack a creation ID. Hash their canonical saved fields so
        // reloading the same save before writing a new revision yields the same identity.
        internal static string Fingerprint(SaveData data)
        {
            using (var stream = new MemoryStream(Encode(data), false)) return Digest(stream);
        }

        private static byte[] Encode(SaveData data)
        {
            var settings = new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                NewLineHandling = NewLineHandling.Entitize,
                Indent = false
            };
            using (var stream = new MemoryStream())
            {
                using (var writer = XmlWriter.Create(stream, settings))
                {
                    writer.WriteStartElement("PageAppend");
                    writer.WriteAttributeString("version", "1");
                    EncodeValue(writer, null, data, 0);
                    writer.WriteEndElement();
                }
                if (stream.Length > MaxXmlSize) throw new InvalidDataException(L10n.Get("CoreSaveTooLarge"));
                return stream.ToArray();
            }
        }

        private static void EncodeValue(XmlWriter writer, string key, SaveData data, int depth)
        {
            if (depth > 64 || data == null) throw new InvalidDataException(L10n.Get("CoreInvalidStructure"));
            var kind = data.GetDataType();
            string tag;
            switch (kind)
            {
                case SaveDataType.Dictionary: tag = "map"; break;
                case SaveDataType.List: tag = "list"; break;
                case SaveDataType.Int: tag = "int"; break;
                case SaveDataType.UnsignedLong: tag = "ulong"; break;
                case SaveDataType.String: tag = "string"; break;
                case SaveDataType.None: tag = "none"; break;
                default: throw new InvalidDataException(L10n.Get("CoreUnsupportedDataType"));
            }
            writer.WriteStartElement(tag);
            if (key != null) writer.WriteAttributeString("key", key);
            switch (kind)
            {
                case SaveDataType.Dictionary:
                    foreach (var pair in data.GetDictionarySelf().OrderBy(p => p.Key, StringComparer.Ordinal))
                        EncodeValue(writer, pair.Key, pair.Value, depth + 1);
                    break;
                case SaveDataType.List:
                    foreach (SaveData child in data) EncodeValue(writer, null, child, depth + 1);
                    break;
                case SaveDataType.Int: writer.WriteValue(data.GetIntSelf()); break;
                case SaveDataType.UnsignedLong: writer.WriteString(XmlConvert.ToString(data.GetUnsignedLongSelf())); break;
                case SaveDataType.String:
                    if (data.GetStringSelf() == null) writer.WriteAttributeString("nil", "true");
                    else writer.WriteString(data.GetStringSelf());
                    break;
            }
            writer.WriteEndElement();
        }

        private static SaveData Decode(XmlElement element, int depth)
        {
            if (depth > 64 || element.NamespaceURI.Length != 0)
                throw new InvalidDataException(L10n.Get("CoreInvalidStructure"));
            switch (element.LocalName)
            {
                case "map":
                    var map = new SaveData(SaveDataType.Dictionary);
                    foreach (var child in element.ChildNodes.OfType<XmlElement>())
                    {
                        string key = child.GetAttributeNode("key")?.Value;
                        if (key == null || map.GetData(key) != null) throw new InvalidDataException(L10n.Get("CoreInvalidField"));
                        map.AddData(key, Decode(child, depth + 1));
                    }
                    return map;
                case "list":
                    var list = new SaveData(SaveDataType.List);
                    foreach (var child in element.ChildNodes.OfType<XmlElement>()) list.AddToList(Decode(child, depth + 1));
                    return list;
                case "int": return new SaveData(XmlConvert.ToInt32(element.InnerText));
                case "ulong": return new SaveData(XmlConvert.ToUInt64(element.InnerText));
                case "string": return new SaveData(element.GetAttribute("nil") == "true" ? null : element.InnerText);
                case "none": return new SaveData();
                default: throw new InvalidDataException(L10n.Get("CoreUnsupportedDataType"));
            }
        }
    }
}
