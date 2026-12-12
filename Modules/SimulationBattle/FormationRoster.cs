using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    internal static class FormationRoster
    {
        internal static XmlElement Export(XmlDocument doc, SephirahType floor, Action<string> requireMod, FormationComposition composition)
        {
            var local = LibraryModel.Instance.GetFloor(floor);
            var members = Reception.GetRoster(floor);
            if (members.Count == 0 || members.Count > 5) throw Invalid("Librarian count", members.Count);
            var roster = doc.CreateElement("Roster");
            Set(roster, "floor", floor);
            Set(roster, "level", local.Level);
            var snapshot = Reception.CreateStage(floor, local.Level);
            Reception.CaptureRewards(snapshot);
            var rewards = Add(roster, "Rewards");
            foreach (var card in snapshot.Abnormalities)
            {
                var entry = Add(rewards, "Abnormality");
                Set(entry, "id", card.id);
                Set(entry, "name", card.Name);
                FormationDependencies.TrackAbnormality(card, requireMod);
            }
            foreach (var card in snapshot.Ego)
            {
                SetId(Add(rewards, "Ego"), card.CardId);
                FormationDependencies.TrackPage(card.CardId, requireMod);
            }
            for (int index = 0; index < local.appliedFormation.PostionList.Count; index++)
            {
                var source = local.GetUnitByPosition(index);
                if (source == null || !members.Remove(source)) continue;
                var member = Add(roster, "Librarian");
                var pos = local.GetFormationPosition(index).Pos;
                Set(member, "x", pos.x);
                Set(member, "y", pos.y);
                WriteUnit(member, source, requireMod, composition);
            }
            if (members.Count != 0) throw Invalid("Floor formation", floor);
            return roster;
        }

        internal static SparringStage Import(XmlElement roster, FormationComposition composition)
        {
            if (roster?.Name != "Roster") throw Invalid("Roster", roster?.Name);
            var floor = EnumValue<SephirahType>(roster, "floor");
            if (floor == SephirahType.None || floor == SephirahType.ETC) throw Invalid("Floor", floor);
            var stage = Reception.CreateStage(floor, Number(roster, "level", 1, 100));
            var rewards = One(roster, "Rewards");
            var abnormalityCatalog = Singleton<EmotionCardXmlList>.Instance;
            foreach (var element in Children(rewards, "Abnormality", 512))
            {
                int id = Number(element, "id");
                string name = Text(element, "name");
                var page = abnormalityCatalog.GetData(id, floor);
                // Floor mods sometimes choose identical numeric IDs. Use the internal name to
                // distinguish their entries and bypass the receiver's progression lock.
                if (page != null && element.HasAttribute("name") && (page.Name ?? "") != name)
                    page = Enumerable.Range(0, stage.FloorLevel + 1)
                        .SelectMany(level => abnormalityCatalog.GetDataListByLevel(floor, level))
                        .FirstOrDefault(candidate => candidate.id == id && (candidate.Name ?? "") == name);
                if (page == null || page.Level > stage.FloorLevel || stage.Abnormalities.Contains(page))
                    throw Invalid("Abnormality page", floor + "/" + id);
                stage.Abnormalities.Add(page);
            }
            var egoPages = Singleton<EmotionEgoXmlList>.Instance.GetDataList(floor);
            foreach (var element in Children(rewards, "Ego", 512))
            {
                var id = Id(element);
                var page = egoPages.Find(x => x.CardId == id);
                if (page == null || ItemXmlDataList.instance.GetCardItem(id, true)?.id != id || stage.Ego.Contains(page))
                    throw Invalid("E.G.O", id);
                stage.Ego.Add(page);
            }
            foreach (var member in Children(roster, "Librarian", 5))
            {
                stage.Guests.Add(ReadUnit(member, stage, composition));
                stage.Positions.Add(new Vector2Int(Number(member, "x", -10000, 10000), Number(member, "y", -10000, 10000)));
            }
            if (stage.Guests.Count == 0) throw Invalid("Librarian count", 0);
            return stage;
        }

        private static void WriteUnit(XmlElement e, UnitDataModel unit, Action<string> require, FormationComposition composition)
        {
            Set(e, "name", unit.name);
            Set(e, "nameId", unit.nameID);
            Set(e, "sephirah", unit.isSephirah);
            Set(e, "gender", unit.gender);
            Set(e, "appearance", unit.appearanceType);
            Set(e, "grade", unit.grade);
            Set(e, "prefix", unit.prefixID);
            Set(e, "postfix", unit.postfixID);
            Set(e, "size", unit.size);
            Set(e, "bonusHp", unit.bonusHp);
            Set(e, "bonusBreak", unit.bonusBreak);
            Set(e, "equipmentLock", unit.forceItemChangeLock);
            if (!string.IsNullOrEmpty(unit.workshopSkin))
            {
                Set(e, "workshopSkin", unit.workshopSkin);
                var skin = Singleton<CustomizingResourceLoader>.Instance.GetWorkshopSkinData(unit.workshopSkin);
                if (!string.IsNullOrEmpty(skin?.contentFolderIdx)) require(skin.contentFolderIdx);
            }
            var face = Add(e, "Appearance");
            var data = unit.customizeData;
            Set(face, "custom", data.UseCustomData);
            Set(face, "height", data.height);
            Set(face, "front", data.frontHairID);
            Set(face, "back", data.backHairID);
            Set(face, "eye", data.eyeID);
            Set(face, "brow", data.browID);
            Set(face, "mouth", data.mouthID);
            Set(face, "head", data.headID);
            Set(face, "hairColor", ColorUtility.ToHtmlStringRGBA(data.hairColor));
            Set(face, "eyeColor", ColorUtility.ToHtmlStringRGBA(data.eyeColor));
            Set(face, "skinColor", ColorUtility.ToHtmlStringRGBA(data.skinColor));
            if (data.specialCustomID != null && !data.specialCustomID.IsNone())
            {
                SetId(Add(face, "Special"), data.specialCustomID);
                Require(data.specialCustomID, require);
            }
            foreach (var model in unit.giftInventory.GetEquippedList())
            {
                var gift = Add(e, "Gift");
                Set(gift, "id", model.ClassInfo.id);
                Set(gift, "show", model.isShowEquipGift);
                if (model.ClassInfo.id < 0)
                {
                    Set(gift, "resource", model.ClassInfo.Resource);
                    Set(gift, "position", model.ClassInfo.Position);
                }
            }
            WriteBook(Add(e, "DefaultBook"), unit.defaultBook, require, composition);
            if (!ReferenceEquals(unit.defaultBook, unit.bookItem))
                WriteBook(Add(e, "EquippedBook"), unit.bookItem, require, composition);
            var costume = unit.GetCustomBookItemData();
            if (costume != null)
            {
                var skin = Add(e, "Costume");
                SetId(skin, costume.BookId);
                composition.WriteFusion(costume, skin);
                Set(skin, "skin", costume.GetCharacterName());
                Require(costume.BookId, require);
            }
        }

        private static UnitDataModel ReadUnit(XmlElement e, SparringStage stage, FormationComposition composition)
        {
            var basic = One(e, "DefaultBook");
            var basicInfo = BookInfo(basic);
            bool patron = Flag(e, "sephirah");
            var unit = new UnitDataModel(basicInfo.id, stage.Floor, patron)
            {
                isSephirah = patron, gender = EnumValue<Gender>(e, "gender"), appearanceType = EnumValue<Gender>(e, "appearance"),
                grade = EnumValue<UnitGradeType>(e, "grade"), prefixID = Number(e, "prefix"), postfixID = Number(e, "postfix"),
                size = Number(e, "size", -10000, 10000), bonusHp = Number(e, "bonusHp", -1000000, 1000000),
                bonusBreak = Number(e, "bonusBreak", -1000000, 1000000), forceItemChangeLock = Flag(e, "equipmentLock"),
                workshopSkin = Text(e, "workshopSkin")
            };
            if (!string.IsNullOrEmpty(unit.workshopSkin) && !Singleton<CustomizingResourceLoader>.Instance.IsExistWorkshopSkinData(unit.workshopSkin))
                throw Invalid("Workshop skin", unit.workshopSkin);
            string name = Text(e, "name");
            unit.SetCustomName(name);
            unit.SetNameId(Number(e, "nameId"));
            unit.SetTempName(name);
            var face = One(e, "Appearance");
            var data = unit.customizeData;
            data.SetCustomData(Flag(face, "custom"));
            data.height = Number(face, "height", 0, 3000);
            data.frontHairID = Number(face, "front");
            data.backHairID = Number(face, "back");
            data.eyeID = Number(face, "eye");
            data.browID = Number(face, "brow");
            data.mouthID = Number(face, "mouth");
            data.headID = Number(face, "head");
            data.hairColor = ParseColor(face, "hairColor");
            data.eyeColor = ParseColor(face, "eyeColor");
            data.skinColor = ParseColor(face, "skinColor");
            var special = One(face, "Special", true);
            data.specialCustomID = special == null ? LorId.None : Id(special);
            foreach (var node in Children(e, "Gift", 64))
            {
                int id = Number(node, "id");
                GiftModel gift;
                if (id < 0)
                {
                    // Native temporary gifts are cosmetic and have session-local negative IDs.
                    var info = new GiftXmlInfo { id = id, Name = "", Resource = Text(node, "resource"), Position = EnumValue<GiftPosition>(node, "position") };
                    gift = new GiftModel(info);
                    if (!unit.giftInventory.AddGift(gift)) throw Invalid("Gift", id);
                }
                else gift = unit.giftInventory.AddGift(id);
                if (gift == null || !unit.giftInventory.Equip(gift)) throw Invalid("Gift", id);
                gift.isShowEquipGift = Flag(node, "show");
            }
            ReadBook(basic, unit.defaultBook, stage, composition);
            var equipped = One(e, "EquippedBook", true);
            if (equipped != null)
            {
                var book = new BookModel(BookInfo(equipped));
                ReadBook(equipped, book, stage, composition);
                unit.EquipBook(book, isEnemySetting: true, force: true);
                if (!ReferenceEquals(unit.bookItem, book)) throw Invalid("Equipped book", book.BookId);
            }
            var costume = One(e, "Costume", true);
            if (costume != null)
            {
                var skin = new BookModel(BookInfo(costume));
                stage.RegisterDetached(skin);
                composition.ReadFusion(skin, costume);
                skin.SetCharacterName(Text(costume, "skin"));
                unit.EquipCustomCoreBook(skin);
                if (!ReferenceEquals(unit.GetCustomBookItemData(), skin)) throw Invalid("Costume", skin.BookId);
            }
            return unit;
        }

        private static void WriteBook(XmlElement e, BookModel book, Action<string> require, FormationComposition composition)
        {
            SetId(e, book.BookId);
            Require(book.BookId, require);
            Set(e, "skin", book.GetCharacterName());
            Set(e, "activeDeck", book.GetCurrentDeckIndex());
            foreach (var deck in book.GetDeckAll_nocopy())
                WriteCards(Add(e, "Deck"), deck.GetAllCardList(), composition);
            if (book.IsFixedDeck()) WriteCards(Add(e, "FixedDeck"), book.GetCardListFromCurrentDeck(), composition);
            // GetOnlyCards is an equip whitelist. PageAppend can enrich it with unused recipes.
            // Required deck cards have already been visited, including equipped exclusive pages.
            foreach (var page in book.GetSoulCards() ?? Enumerable.Empty<DiceCardXmlInfo>())
                FormationDependencies.TrackPage(page.id, require);
            foreach (var soul in book.ClassInfo.EquipEffect.CardList)
                FormationDependencies.TrackPage(new LorId(soul.cardId), require);
            foreach (var id in book.ClassInfo.EquipEffect.PassiveList)
            {
                var native = Singleton<PassiveXmlList>.Instance.GetData(id);
                if (native != null) FormationDependencies.TrackPassive(native, require);
            }
            var donors = book.GetEquipedBookList(origin: true);
            foreach (var donor in donors)
            {
                var entry = Add(e, "NativeDonor");
                SetId(entry, donor.BookId);
                composition.WriteFusion(donor, entry);
                Set(entry, "skin", donor.GetCharacterName());
                Require(donor.BookId, require);
            }
            foreach (var slot in book.GetPassiveModelList())
            {
                var origin = slot.originpassive;
                var active = slot.originData?.currentpassive;
                if (origin == null || active == null) throw Invalid("Passive on key page", book.BookId);
                var passive = Add(e, "Passive");
                SetId(passive, origin.id);
                SetId(Add(passive, "Active"), active.id);
                int donorIndex = donors.FindIndex(x => x.instanceId == slot.originData.receivepassivebookId);
                if (donorIndex >= 0) Set(passive, "donor", donorIndex);
                FormationDependencies.TrackPassive(origin, require);
                FormationDependencies.TrackPassive(active, require);
            }
            composition.WriteExtra(book, e);
            FormationAccessories.Write(book, e, require);
        }

        private static void WriteCards(XmlElement deck, IEnumerable<DiceCardXmlInfo> pages, FormationComposition composition)
        {
            foreach (var page in pages)
            {
                var card = Add(deck, "Card");
                SetId(card, page.id);
                composition.WritePage(page, card);
            }
        }

        private static void ReadBook(XmlElement e, BookModel book, SparringStage stage, FormationComposition composition)
        {
            stage.RegisterDetached(book);
            composition.ReadFusion(book, e);
            book.SetCharacterName(Text(e, "skin"));
            var decks = book.GetDeckAll_nocopy();
            var nodes = Children(e, "Deck", decks.Count);
            if (nodes.Count != decks.Count) throw Invalid("Deck count", nodes.Count);
            for (int i = 0; i < decks.Count; i++)
            {
                var cards = decks[i].GetCardList_nocopy();
                cards.Clear();
                foreach (var node in Children(nodes[i], "Card", 512))
                    cards.Add(composition.ReadPage(node, Id(node)));
            }
            int active = Number(e, "activeDeck", 0, decks.Count - 1);
            book.ChangeDeck(active);
            if (book.GetCurrentDeckIndex() != active) throw Invalid("Active deck", active);
            var fixedDeck = One(e, "FixedDeck", true);
            if (book.IsFixedDeck() != (fixedDeck != null)) throw Invalid("Fixed deck", book.BookId);
            if (fixedDeck != null)
            {
                var available = book.GetCardListFromCurrentDeck().Select(x => x.id).OrderBy(x => x);
                var sent = Children(fixedDeck, "Card", 512).Select(card => composition.ReadPage(card, Id(card)).id).OrderBy(x => x);
                if (!available.SequenceEqual(sent)) throw Invalid("Fixed-deck contents", book.BookId);
            }
            var slots = book.GetPassiveModelList();
            slots.Clear();
            var donors = new List<BookModel>();
            foreach (var node in Children(e, "NativeDonor", 64))
            {
                var donor = new BookModel(BookInfo(node));
                stage.RegisterDetached(donor);
                composition.ReadFusion(donor, node);
                donor.SetCharacterName(Text(node, "skin"));
                donor.originData.equipedPassiveBookInstanceId = book.instanceId;
                donor.InitReservedDataForPassiveSuccession();
                donor.TryGainUniquePassive();
                foreach (var slot in donor.GetPassiveModelList()) slot.InitReservedData();
                book.originData.equipedBookIdListInPassive.Add(donor.instanceId);
                donors.Add(donor);
            }
            book.InitReservedDataForPassiveSuccession();
            foreach (var node in Children(e, "Passive", 256))
            {
                var origin = PassiveInfo(node, composition);
                var applied = PassiveInfo(One(node, "Active"), composition);
                int sourceId = book.instanceId;
                if (node.HasAttribute("donor"))
                {
                    var donor = donors[Number(node, "donor", 0, donors.Count - 1)];
                    var source = donor.GetPassiveModelList().Find(p => p.originpassive.id == applied.id);
                    if (source == null) throw Invalid("Native donor passive", applied.id);
                    source.originData.givePassiveBookId = book.instanceId;
                    source.InitReservedData();
                    sourceId = donor.instanceId;
                }
                var slot = new PassiveModel(book.instanceId) { originpassive = origin,
                    originData = new PassiveModel.PassiveModelSavedData(applied, sourceId, book.instanceId) };
                slot.InitReservedData();
                slots.Add(slot);
            }
            composition.ReadExtra(book, e);
            FormationAccessories.Read(book, e);
        }

        internal static XmlElement Add(XmlElement parent, string name) => (XmlElement)parent.AppendChild(parent.OwnerDocument.CreateElement(name));
        private static void Set(XmlElement e, string name, object value) => e.SetAttribute(name, Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
        internal static void SetId(XmlElement e, LorId id) { Set(e, "package", id.packageId); Set(e, "id", id.id); }
        private static void Require(LorId id, Action<string> require) { if (id.IsWorkshop()) require(id.packageId); }
        internal static LorId Id(XmlElement e) => new LorId(Text(e, "package"), Number(e, "id"));
        private static InvalidDataException Invalid(string field, object value) => new InvalidDataException(field + ": " + value);

        private static string Text(XmlElement e, string key)
        {
            string value = e.GetAttribute(key);
            if (value.Length > 1024) throw Invalid(e.Name + "/" + key, "too long");
            return value;
        }

        private static int Number(XmlElement e, string key, int min = int.MinValue, int max = int.MaxValue)
        {
            string value = Text(e, key);
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) || result < min || result > max)
                throw Invalid(e.Name + "/" + key, value);
            return result;
        }

        private static bool Flag(XmlElement e, string key)
        {
            if (!bool.TryParse(Text(e, key), out bool value)) throw Invalid(e.Name + "/" + key, Text(e, key));
            return value;
        }

        private static T EnumValue<T>(XmlElement e, string key) where T : struct
        {
            if (!Enum.TryParse(Text(e, key), out T value) || !Enum.IsDefined(typeof(T), value))
                throw Invalid(e.Name + "/" + key, Text(e, key));
            return value;
        }

        private static Color ParseColor(XmlElement e, string key)
        {
            string value = Text(e, key);
            if (value.Length != 8 || !ColorUtility.TryParseHtmlString("#" + value, out Color color)) throw Invalid(key, value);
            return color;
        }

        private static List<XmlElement> Children(XmlElement e, string name, int max)
        {
            var result = new List<XmlElement>();
            foreach (XmlNode node in e.ChildNodes)
                if (node is XmlElement element && element.Name == name)
                {
                    if (result.Count == max) throw Invalid(e.Name + "/" + name, "too many");
                    result.Add(element);
                }
            return result;
        }

        internal static XmlElement One(XmlElement e, string name, bool optional = false)
        {
            var value = Children(e, name, 1).FirstOrDefault();
            if (value == null && !optional) throw Invalid(e.Name, "missing " + name);
            return value;
        }

        private static BookXmlInfo BookInfo(XmlElement e)
        {
            var id = Id(e);
            var info = Singleton<BookXmlList>.Instance.GetData(id);
            if (info == null || info.isError || info.id != id) throw Invalid("Key page", id);
            return info;
        }

        private static PassiveXmlInfo PassiveInfo(XmlElement e, FormationComposition composition)
        {
            var id = composition.ResolvePassiveId(Id(e));
            var info = Singleton<PassiveXmlList>.Instance.GetData(id);
            if (info == null || info.id != id) throw Invalid("Passive", id);
            return info;
        }
    }
}
