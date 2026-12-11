using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using Mod;
using UnityEngine;

namespace BEPLibraryShop
{
    internal static class EnemyDeckAccessories
    {
        private static readonly Dictionary<LorId, LorId> byDeck = new Dictionary<LorId, LorId>();

        internal static AccessoryDef Find(LorId deck) =>
            deck != null && byDeck.TryGetValue(deck, out var accessoryId) ? ShopCatalog.FindAccessory(accessoryId) : null;

        internal static void Reload()
        {
            byDeck.Clear();
            foreach (var mod in Singleton<ModContentManager>.Instance.GetAllMods())
            {
                if (!mod.activated) continue;
                var file = mod.invInfo.fileInfo?.enemyDeckFile;
                if (string.IsNullOrWhiteSpace(file?.relativePath)) continue;
                string owner = mod.invInfo.workshopInfo.uniqueId;
                try
                {
                    // Invitation file paths conventionally start with a slash relative to the mod.
                    string path = Path.Combine(mod.dirInfo.FullName, file.relativePath.TrimStart('/', '\\'));
                    if (File.Exists(path)) ReadDecks(path, owner);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[BEPLibraryShop] Enemy deck in " + owner + ": " + e.Message);
                }
            }
        }

        private static void ReadDecks(string path, string owner)
        {
            var xml = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(path, new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit }))
                xml.Load(reader);

            foreach (XmlElement deck in xml.SelectNodes("/DeckXmlRoot/Deck[Accessory]"))
            {
                string id = deck.GetAttribute("ID");
                try
                {
                    var deckId = new LorId(owner, Number(id));
                    var slots = deck.SelectNodes("Accessory");
                    if (slots.Count != 1) throw new InvalidDataException("Expected one <Accessory> per equipped deck.");
                    var slot = (XmlElement)slots[0];
                    var reference = new LorIdXml(slot.GetAttribute("Pid").Trim(), Number(slot.InnerText));
                    var accessoryId = LorId.MakeLorId(reference, owner);
                    if (!ShopCatalog.HasDefinition(accessoryId)) throw new InvalidDataException("Unknown accessory " + accessoryId);
                    byDeck.Add(deckId, accessoryId);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[BEPLibraryShop] " + path + " [Deck " + id + "]: " + e.Message);
                }
            }
        }

        private static int Number(string value) =>
            int.Parse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
