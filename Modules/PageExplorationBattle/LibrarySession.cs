using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BEPFTU.Base;
using DeviceOfHermes;
using HarmonyLib;
using LOR_DiceSystem;
using UI;
using ClearStageInfo = StageClearInfoListModel.StageInfo;

namespace BEPFTU.PageExplorationBattle
{
    // Never call LibraryModel.Init/LoadFromSaveData on the temporary library.
    // Those methods reset shop, story and page composition data in other DLLs.
    internal sealed class LibrarySession
    {
        private static readonly FieldInfo Library = typeof(LibraryModel).Field("_instance");
        private static readonly MethodInfo Clone = typeof(object).Method("MemberwiseClone");
        private static readonly AccessTools.FieldRef<LibraryModel, List<LibraryFloorModel>> Floors =
            typeof(LibraryModel).FieldRefAccess<List<LibraryFloorModel>>("_floorList");
        private static readonly AccessTools.FieldRef<LibraryFloorModel, List<UnitDataModel>> Units =
            typeof(LibraryFloorModel).FieldRefAccess<List<UnitDataModel>>("_unitDataList");
        private static readonly AccessTools.FieldRef<UnitDataModel, BookModel> DefaultBook =
            typeof(UnitDataModel).FieldRefAccess<BookModel>("_defaultBook");
        private static readonly AccessTools.FieldRef<LibraryModel, List<string>> Stories =
            typeof(LibraryModel).FieldRefAccess<List<string>>("_storySeeInfo");
        private static readonly AccessTools.FieldRef<StageClearInfoListModel, Dictionary<LorId, ClearStageInfo>> Stages =
            typeof(StageClearInfoListModel).FieldRefAccess<Dictionary<LorId, ClearStageInfo>>("_stageInfoList");
        private static readonly AccessTools.FieldRef<StageClearInfoListModel, HashSet<LorId>> Unlocked =
            typeof(StageClearInfoListModel).FieldRefAccess<HashSet<LorId>>("_stageUnlocked");

        private readonly LibraryModel original = LibraryModel.Instance;
        private readonly StageModel previousBattle = Singleton<StageController>.Instance.GetStageModel();
        private readonly SephirahType previousBattleFloor = Singleton<StageController>.Instance.CurrentFloor;
        private readonly int previousWave = Singleton<StageController>.Instance.CurrentWave;
        private readonly LibraryModel library;
        private readonly HashSet<SephirahType> opened;
        private readonly List<Action<bool>> switches = new List<Action<bool>>();
        private readonly Dictionary<int, BookModel> owned = new Dictionary<int, BookModel>();
        private readonly Dictionary<int, UnitDataModel> librarians = new Dictionary<int, UnitDataModel>();
        internal readonly Dictionary<int, BookXmlInfo> BookXml = new Dictionary<int, BookXmlInfo>();
        internal readonly Dictionary<string, string> SkinSources = new Dictionary<string, string>();
        internal readonly ExplorationCardCatalog CardXml = new ExplorationCardCatalog();
        internal readonly ExplorationData Data;
        internal readonly SephirahType PreviousFloor;
        internal readonly UnitDataModel PreviousUnit;
        internal readonly StageClassInfo PreviousStage;

        internal LibrarySession(ExplorationData data)
        {
            Data = data;
            var ui = UI.UIController.Instance;
            PreviousFloor = ui.CurrentSephirah;
            PreviousUnit = ui.CurrentUnit;
            PreviousStage = ui.CurrentStageInfo;
            library = (LibraryModel)Clone.Invoke(original, null);
            Floors(library) = new List<LibraryFloorModel>();
            var history = (PlayHistoryModel)Clone.Invoke(original.PlayHistory, null);
            history.Start_EndContents = history.Start_TheBlueReverberationPrimaryBattle = 0;
            foreach (var flag in typeof(PlayHistoryModel).GetFields())
                if (flag.Name.StartsWith("tutorial_", StringComparison.Ordinal) && flag.FieldType == typeof(int)) flag.SetValue(history, 1);
            history.Tutorial_GetFirstCoreBook = 1;
            typeof(LibraryModel).Field("_playHistory").SetValue(library, history);
            typeof(LibraryModel).Field("_customStorage").SetValue(library, new CustomSaveStorageModel());
            opened = new HashSet<SephirahType>(original.GetOpenedSephirahList());
            typeof(LibraryModel).Field("_openedSephirah").SetValue(library, opened);
            typeof(LibraryModel).Field("_openedChapterPrologue").SetValue(library, new HashSet<int>());
            Stories(library) = new List<string>(Stories(original));
            // Clear info is read by UI locks. Give it an independent copy, without
            // serializing LorIds through the global save manager's package table.
            var clear = new StageClearInfoListModel();
            Stages(clear) = Stages(original.ClearInfo).ToDictionary(x => x.Key, x => new ClearStageInfo {
                stageId = x.Key, clearCount = x.Value.clearCount });
            Unlocked(clear) = new HashSet<LorId>(Unlocked(original.ClearInfo));
            typeof(LibraryModel).Field("_clearInfo").SetValue(library, clear);
            Isolate<InventoryModel>();
            Isolate<BookInventoryModel>();
            Isolate<CustomCoreBookInventoryModel>();
            Isolate<DropBookInventoryModel>();
            Isolate<DeckListModel>();
            Isolate<LibraryQuestManager>();
        }

        private void Isolate<T>() where T : class, new()
        {
            var field = typeof(Singleton<T>).Field("_instance");
            T main = Singleton<T>.Instance, separate = new T();
            switches.Add(active => field.SetValue(null, active ? separate : main));
        }

        internal void Switch(bool active)
        {
            Library.SetValue(null, active ? library : original);
            foreach (var change in switches) change(active);
            ExplorationServices.Active = active;
        }

        internal void RestoreBattle()
        {
            var controller = Singleton<StageController>.Instance;
            if (!IsGenerated(controller.GetStageModel()?.ClassInfo?.id)) return;
            typeof(StageController).Field("_stageModel").SetValue(controller, previousBattle);
            controller.SetCurrentSephirah(previousBattleFloor);
            controller.SetCurrentWave(previousWave);
        }

        internal void Populate(Random random)
        {
            Singleton<CustomCoreBookInventoryModel>.Instance.Init();
            Singleton<InventoryModel>.Instance.Init();
            Singleton<BookInventoryModel>.Instance.Init();
            Singleton<DeckListModel>.Instance.Init();
            Singleton<DropBookInventoryModel>.Instance.Init();
            Singleton<LibraryQuestManager>.Instance.Init();
            // The native sidebar (including the extra menu) is hidden before the
            // second reception. Unlock it only in the independent library.
            if (library.ClearInfo.GetClearCount(2) == 0) library.ClearInfo.AddClearCount(2);

            Data.ReleaseMissingFloors(opened);
            foreach (var card in Data.Cards) CardXml.Add(card.Page);
            var slots = Singleton<DeckListModel>.Instance.DeckListData;
            for (int i = 0; i < Data.Presets.Count; i++)
            {
                slots[i].Name = Data.Presets[i].Name;
                Fill(slots[i].Deck, Data.Presets[i].Cards);
            }
            foreach (var book in Data.Books) AddBook(book);

            // The native Deck 1 is the standard librarian starting deck. Never
            // copy the actual (possibly edited) decks on the original floor.
            var basics = Singleton<DeckXmlList>.Instance.GetData(new LorId(1)).cardIdList
                .Select(id => ItemXmlDataList.instance.GetCardItem(id)).Where(IsBasic).Select(x => -x.id.id).ToList();
            if (basics.Count != 9)
                basics = ItemXmlDataList.instance.GetBasicCardList().Where(IsBasic)
                    .SelectMany(x => Enumerable.Repeat(-x.id.id, 2)).Take(9).ToList();
            if (basics.Count != 9) throw new InvalidDataException("Basic librarian deck unavailable.");

            foreach (var source in Floors(original))
            {
                var floor = new LibraryFloorModel();
                floor.Init(source.Sephirah);
                floor.SetLevel(source.Level);
                floor.SetOpenedUnitCount(5);
                Floors(library).Add(floor);
                if (!opened.Contains(source.Sephirah)) continue;
                var originals = Units(source);
                var units = floor.GetUnitDataList();
                for (int i = 0; i < units.Count; i++)
                {
                    var row = Data.Roster.SingleOrDefault(r => r.Floor == floor.Sephirah && r.Index == i);
                    if (row == null)
                    {
                        row = new Librarian { Floor = floor.Sephirah, Index = i, Default = new KeyPage {
                            Page = ExplorationGenerator.Starter(random, Data.NextId), Deck = new List<int>(basics) } };
                        Data.Roster.Add(row);
                    }
                    var unit = units[i];
                    var sourceUnit = originals[i];
                    unit.SetCustomName(sourceUnit.name);
                    if (unit.isSephirah) unit.SetTempName(sourceUnit.name);
                    if (sourceUnit.nameID >= 0) unit.SetNameId(sourceUnit.nameID);
                    row.Default.Page.Name = "探索司書・" + sourceUnit.name;
                    unit.SetCustomizingData(sourceUnit.customizeData);
                    unit.customizeData.SetCustomData(sourceUnit.customizeData.UseCustomData);
                    unit.gender = sourceUnit.gender;
                    unit.appearanceType = sourceUnit.appearanceType;
                    var info = row.Default.Page.ToXml();
                    info.optionList.Add(BookOption.Basic);
                    CopyStarterSkin(info, unit.defaultBook.ClassInfo);
                    BookXml.Add(info.id.id, info);
                    var home = new BookModel(info);
                    home.SetBasicBookOwner(unit);
                    home.TryGainUniquePassive();
                    Fill(home, row.Default.Deck);
                    DefaultBook(unit) = home;
                    unit.EquipBook(row.Equipped == 0 ? null : owned[row.Equipped], isEnemySetting: true, force: true);
                    librarians.Add(info.id.id, unit);
                }
            }
            foreach (var pair in Data.Loose())
            {
                var id = CardXml[pair.Key].id;
                if (pair.Value == 0) Singleton<InventoryModel>.Instance.CreateEmptyItem(id);
                else Singleton<InventoryModel>.Instance.AddCard(id, pair.Value);
            }
        }

        // The starter retains its own stats and ID. Workshop appearances are
        // addressed by both package and name, including in floor mods' renderers.
        internal void CopyStarterSkin(BookXmlInfo home, BookXmlInfo source)
        {
            home.CharacterSkin = new List<string>(source.CharacterSkin);
            home.skinType = source.skinType;
            if (source.skinType != "Custom" || string.IsNullOrEmpty(source.workshopID)) return;
            foreach (var skin in source.CharacterSkin)
                if (!string.IsNullOrEmpty(skin)) SkinSources[skin] = source.workshopID;
        }

        internal BookModel AddBook(KeyPage row)
        {
            // Replace the encounter definition before the reward is instantiated.
            var info = row.Page.ToXml();
            BookXml[row.Page.Id] = info;
            var book = Singleton<BookInventoryModel>.Instance.CreateBook(info.id);
            Fill(book, row.Deck);
            owned.Add(row.Page.Id, book);
            return book;
        }

        internal bool Owns(BookModel book) => book != null && IsGenerated(book.BookId) &&
            owned.TryGetValue(book.BookId.id, out var current) && ReferenceEquals(current, book);

        internal void RemoveBook(BookModel book)
        {
            book.EmptyDeckToInventoryAll();
            if (!Singleton<BookInventoryModel>.Instance.RemoveBook(book)) throw new InvalidOperationException("Book unavailable.");
            owned.Remove(book.BookId.id);
            BookXml.Remove(book.BookId.id);
            Data.Books.RemoveAll(x => x.Page.Id == book.BookId.id);
        }

        internal void RemoveCard(CombatPage stock, int count)
        {
            var inventory = Singleton<InventoryModel>.Instance;
            var id = CardXml[stock.Page.Id].id;
            if (!inventory.RemoveCard(id, count)) throw new InvalidOperationException("バトルページを取り出せませんでした。");
            stock.Copies -= count;
            if (stock.Copies != 0) return;
            inventory.GetCardListOrigin().RemoveAll(x => x.GetID() == id);
            foreach (var slot in Singleton<DeckListModel>.Instance.DeckListData)
                slot.Deck.GetCardList_nocopy().RemoveAll(card => card.id == id);
            Data.Cards.Remove(stock);
            CardXml.Remove(stock.Page.Id);
        }

        internal static bool IsGenerated(LorId id) => id?.packageId == ExplorationGenerator.PackageId;
        internal static bool IsBasic(DiceCardXmlInfo page) => page != null && page.id.IsBasic() && page.optionList.Contains(CardOption.Basic);

        private void Fill(BookModel book, List<int> ids) => Fill(book.GetDeckAll_nocopy()[0], ids);

        private void Fill(DeckModel target, List<int> ids)
        {
            var deck = target.GetCardList_nocopy();
            deck.Clear();
            foreach (int id in ids)
            {
                var card = id > 0 ? CardXml[id] : ItemXmlDataList.instance.GetCardItem(checked(-id));
                if (id <= 0 && !IsBasic(card)) throw new InvalidDataException("Invalid basic page: " + id);
                deck.Add(card);
            }
        }

        private static int CardId(DiceCardXmlInfo card) => IsBasic(card) ? -card.id.id :
            IsGenerated(card.id) ? card.id.id : throw new InvalidDataException("Foreign card in exploration deck.");

        private static List<int> Deck(BookModel book) => book.GetCardListFromCurrentDeck().Select(CardId).ToList();

        internal void Capture()
        {
            foreach (var row in Data.Roster)
            {
                if (!librarians.TryGetValue(row.Default.Page.Id, out var unit)) continue;
                row.Default.Deck = Deck(unit.defaultBook);
                row.Equipped = unit.defaultBook == unit.bookItem ? 0 : unit.bookItem.BookId.id;
            }
            foreach (var book in Data.Books) book.Deck = Deck(owned[book.Page.Id]);
            // Presets are references only. They do not reserve copies in the inventory.
            Data.Presets = Singleton<DeckListModel>.Instance.DeckListData.Select(slot => new DeckPreset {
                Name = slot.Name, Cards = slot.Deck.GetAllCardList().Select(CardId).ToList() }).ToList();
            foreach (var pair in Data.Loose())
                if (Singleton<InventoryModel>.Instance.GetCardCount(CardXml[pair.Key].id) != pair.Value)
                    throw new InvalidDataException("Exploration card count mismatch: " + pair.Key);
        }

        internal UnitDataModel Guest(GeneratedGuest guest)
        {
            foreach (var card in guest.Cards) CardXml.Add(card);
            var info = guest.Book.ToGuestXml(guest.IsBoss);
            BookXml.Add(guest.Book.Id, info);
            // Use an ordinary base model for the native customization and dialog
            // initialization. The enemy has no entry in either inventory.
            var unit = new UnitDataModel(11);
            unit.SetCustomName(guest.Book.Name);
            var book = new BookModel(info);
            book.TryGainUniquePassive();
            Fill(book, guest.Deck);
            unit.EquipBook(book, isEnemySetting: true, force: true);
            return unit;
        }

        internal void ClearUnowned()
        {
            var kept = new HashSet<int>(Data.AllBooks.Select(x => x.Page.Id).Concat(Data.Cards.Select(x => x.Page.Id)));
            foreach (var id in BookXml.Keys.Where(id => !kept.Contains(id)).ToList()) BookXml.Remove(id);
            foreach (var id in CardXml.Keys.Where(id => !kept.Contains(id)).ToList()) CardXml.Remove(id);
        }
    }
}
