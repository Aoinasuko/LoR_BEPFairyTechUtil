using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Xml.Serialization;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPFTU.RuinaDuelPatch
{
    internal static partial class GeneratedPages
    {
        private const string Explore = "BEPFTU.PageExplorationBattle.";
        private const string CatalogType = Explore + "ExplorationCardCatalog";
        private static object catalog;

        private sealed partial class Writer
        {
            // CampaignCatalog keeps the original rolls even after the player consumes
            // the last copy as a material. Send just the referenced B/C entries.
            private void TrackRoll(char kind, int slot)
            {
                string key = Key(kind, slot);
                if (Data.GetData(key) != null) return;
                var archive = (SaveData)AccessTools.Field(Bridge.Type(Explore + "CampaignCatalog"), "archive").GetValue(null);
                var row = archive.GetData(key);
                if (row == null || Data.GetDictionarySelf().Count >= MaxDefinitions)
                    throw new InvalidDataException("Missing exploration page: " + key);
                Data.AddData(key, row);
            }
        }

        private sealed partial class Reader
        {
            private object Roll(char kind, int slot, int alias)
            {
                bool book = kind == 'B';
                string key = Key(kind, slot);
                string raw = data.GetData(key)?.GetStringSelf();
                if (string.IsNullOrEmpty(raw) || raw.Length > 32768)
                    throw new InvalidDataException("Invalid exploration page: " + key);
                var source = Bridge.Type(Explore + "CampaignCatalog") ??
                    throw new InvalidDataException("Enable Page Exploration Battle to use generated pages.");
                var format = (XmlSerializer)AccessTools.Field(source, book ? "BookFormat" : "CardFormat").GetValue(null);
                object page;
                using (var gzip = new GZipStream(new MemoryStream(Convert.FromBase64String(raw)), CompressionMode.Decompress))
                using (var reader = XmlReader.Create(gzip, new XmlReaderSettings
                {
                    XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 65536
                }))
                    page = format.Deserialize(reader);
                var id = AccessTools.Field(page.GetType(), "Id");
                int danger = (int)AccessTools.Field(page.GetType(), "Danger").GetValue(page);
                if ((int)id.GetValue(page) != slot || danger < 1 || danger > 7)
                    throw new InvalidDataException("Invalid exploration roll: " + key);
                id.SetValue(page, alias);
                return page;
            }

            internal LorId BookId(LorId id)
            {
                if (id.packageId != Exploration) return id;
                var alias = new LorId(Exploration, Alias(id.id));
                if (!Books.ContainsKey(alias))
                {
                    var roll = Roll('B', id.id, alias.id);
                    var xml = (BookXmlInfo)Bridge.Method(Explore + "GeneratedBook", "ToXml").Invoke(roll, null);
                    if (xml.id != alias || xml.EquipEffect.Hp < 1 || xml.EquipEffect.Hp > 9999 ||
                        xml.EquipEffect.Break < 1 || xml.EquipEffect.Break > 9999 ||
                        xml.speedDiceNumber < 1 || xml.speedDiceNumber > 12 || xml.EquipEffect.PassiveList.Count > 50)
                        throw new InvalidDataException("Invalid generated key page: " + id);
                    Books.Add(alias, xml);
                }
                return alias;
            }

            private static void ValidateEffect(object source, bool page)
            {
                var effect = AccessTools.Field(source.GetType(), "Effect").GetValue(source);
                if (effect != null) Bridge.Method(Explore + "ExplorationEffect", "Validate").Invoke(effect, new object[] { page });
            }

            private DiceCardXmlInfo ReadCard(int slot, LorId alias)
            {
                var roll = Roll('C', slot, alias.id);
                var dice = (Array)AccessTools.Field(roll.GetType(), "Dice").GetValue(roll);
                if (dice == null || dice.Length < 1 || dice.Length > 16)
                    throw new InvalidDataException("Invalid generated dice count: " + slot);
                ValidateEffect(roll, true);
                foreach (var die in dice) ValidateEffect(die, false);
                // The Util's own Add installs script factories, per-die markers,
                // recollection and incineration. Its Clear releases keyword ownership.
                if (catalog == null) catalog = Activator.CreateInstance(Bridge.Type(CatalogType), true);
                Bridge.Method(CatalogType, "Add").Invoke(catalog, new[] { roll });
                return (DiceCardXmlInfo)Bridge.Method(CatalogType, "get_Item").Invoke(catalog, new object[] { alias.id });
            }
        }
    }
}
