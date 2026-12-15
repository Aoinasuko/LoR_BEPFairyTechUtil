using System.Collections.Generic;
using System.IO;
using DeviceOfHermes;
using GameSave;
using HarmonyLib;

namespace BEPPageAppend
{
    internal static partial class ExtendedAttribution
    {
        private static SaveData pending;
        private static readonly AccessTools.FieldRef<LibraryFloorModel, List<UnitDataModel>> AllUnits =
            typeof(LibraryFloorModel).FieldRefAccess<List<UnitDataModel>>("_unitDataList");

        internal static void Reset()
        {
            Assigned.Clear();
            pending = null;
        }

        private static bool IsOwned(BookModel book)
        {
            var inventory = Singleton<BookInventoryModel>.Instance;
            if (book.basicBookOwner == null)
                return book == inventory.GetBlackSilenceBook() || book == inventory.GetBookByInstanceId(book.instanceId);
            var unit = book.basicBookOwner;
            return unit.defaultBook == book && FloorUnits(unit.OwnerSephirah)?.Contains(unit) == true;
        }

        private static List<UnitDataModel> FloorUnits(SephirahType sephirah)
        {
            var floor = LibraryModel.Instance.GetFloor(sephirah);
            // Use the full saved list, even when a floor temporarily has fewer active librarians.
            return floor == null ? null : AllUnits(floor);
        }

        private static SaveData EncodeBook(BookModel book)
        {
            var data = new SaveData();
            data.AddData("instance", new SaveData(book.instanceId));
            data.AddData("package", new SaveData(book.BookId.packageId));
            data.AddData("id", new SaveData(book.BookId.id));
            // Default key pages on different librarians all have native instance ID zero.
            var owner = book.basicBookOwner;
            if (owner != null)
            {
                data.AddData("floor", new SaveData((int)owner.OwnerSephirah));
                data.AddData("unit", new SaveData(FloorUnits(owner.OwnerSephirah).IndexOf(owner)));
            }
            return data;
        }

        private static BookModel DecodeBook(SaveData data)
        {
            if (data?.GetData("package") == null || data.GetData("id") == null || data.GetData("instance") == null) return null;
            var inventory = Singleton<BookInventoryModel>.Instance;
            int instance = data.GetInt("instance");
            BookModel book;
            if (data.GetData("floor") != null)
            {
                var units = FloorUnits((SephirahType)data.GetInt("floor"));
                int index = data.GetInt("unit");
                book = units != null && index >= 0 && index < units.Count ? units[index].defaultBook : null;
            }
            else book = instance == inventory.blackSilenceBookInstanceId ? inventory.GetBlackSilenceBook() : inventory.GetBookByInstanceId(instance);
            return book?.ClassInfo != null && book.instanceId == instance &&
                book.BookId == new LorId(data.GetString("package"), data.GetInt("id")) ? book : null;
        }

        internal static SaveData Export()
        {
            var all = new SaveData(SaveDataType.List);
            foreach (var draft in Assigned.Values)
            {
                var row = EncodeBook(draft.Target);
                var donors = new SaveData(SaveDataType.List);
                foreach (var donor in draft.Donors)
                {
                    var source = EncodeBook(donor);
                    var passives = new SaveData(SaveDataType.List);
                    foreach (var passive in draft.GetPassives(donor))
                    {
                        var id = new SaveData();
                        id.AddData("id", new SaveData(passive.id.id));
                        id.AddData("package", new SaveData(passive.id.packageId));
                        passives.AddToList(id);
                    }
                    source.AddData("passives", passives);
                    donors.AddToList(source);
                }
                row.AddData("donors", donors);
                all.AddToList(row);
            }
            return all;
        }

        internal static void QueueRestore(SaveData data)
        {
            if (data != null && data.GetDataType() != SaveDataType.List)
                throw new InvalidDataException(L10n.Get("CoreUnreadableSaveFormat"));
            pending = data;
        }

        internal static void RestoreAfterBooks()
        {
            if (pending == null) return;
            var saved = pending;
            pending = null;
            foreach (SaveData row in saved)
            {
                var target = DecodeBook(row);
                if (!CanReceive(target) || Assigned.ContainsKey(target)) continue;
                var donors = row.GetData("donors");
                if (donors?.GetDataType() != SaveDataType.List) continue;
                var draft = new AttributionDraft(target);
                foreach (SaveData source in donors)
                {
                    var passiveIds = source.GetData("passives");
                    var donor = DecodeBook(source);
                    // Playing with the mod removed can equip or reattribute an old donor.
                    // Respect its current owner and rebuild only assignments still possible.
                    if (passiveIds?.GetDataType() != SaveDataType.List || !draft.AddDonor(donor)) continue;
                    foreach (SaveData id in passiveIds)
                        draft.Select(donor, new LorId(id.GetString("package"), id.GetInt("id")));
                }
                Set(draft);
            }
        }
    }
}
