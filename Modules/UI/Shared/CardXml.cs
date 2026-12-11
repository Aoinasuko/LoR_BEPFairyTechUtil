using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using Mod;

namespace BEPKeywordSet
{
    internal static class CardXml
    {
        internal static void ReadAll(Action<XmlElement, LorId> read)
        {
            foreach (var mod in Singleton<ModContentManager>.Instance.GetAllMods())
            {
                string relative = mod.invInfo?.fileInfo?.combatPageFile?.relativePath;
                if (!mod.activated || string.IsNullOrWhiteSpace(relative)) continue;
                string path = Path.Combine(mod.dirInfo.FullName, relative.TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (!File.Exists(path)) continue;
                try
                {
                    ReadFile(path, mod.invInfo.workshopInfo.uniqueId, read);
                }
                catch (Exception error) when (error is IOException || error is XmlException || error is ArgumentException || error is UnauthorizedAccessException)
                {
                    Singleton<ModContentManager>.Instance.AddWarningLog("[B.E.P Fairy Tech Util] " + path + ": " + error.Message);
                }
            }
        }

        internal static void ReadFile(string path, string package, Action<XmlElement, LorId> read)
        {
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(path)) document.Load(reader);
            var seen = new HashSet<int>();
            foreach (XmlElement card in document.SelectNodes("/DiceCardXmlRoot/Card"))
                if (int.TryParse(card.GetAttribute("ID"), out int id) && seen.Add(id))
                    read(card, new LorId(package, id));
        }
    }
}
