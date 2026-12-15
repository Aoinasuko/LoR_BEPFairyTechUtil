using System;
using BEPFTU.Base;
using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;

namespace BEPFTU.SwapLibrarian
{
    internal static class LibrarianSwap
    {
        private static readonly AccessTools.FieldRef<UnitDataModel, SephirahType> Owner =
            typeof(UnitDataModel).FieldRefAccess<SephirahType>("_ownerSephirah");
        private static readonly Action<BookModel, BookXmlInfo> SetPage =
            AccessTools.MethodDelegate<Action<BookModel, BookXmlInfo>>(
                AccessTools.DeclaredMethod(typeof(BookModel), "SetXmlInfo"));

        internal static bool CanDrag(UnitDataModel unit)
        {
            if (ExplorationServices.Active || unit == null || unit.isSephirah || unit.IsLockUnit() ||
                unit.IsChangeItemLock() || unit.isLockUnitForBluePrimary()) return false;
            var library = LibraryModel.Instance;
            return library.IsOpenedSephirah(unit.OwnerSephirah) &&
                !library.IsClearTheBlueReverberationPrimary(unit.OwnerSephirah);
        }

        internal static bool TrySwap(UnitDataModel source, UnitDataModel target)
        {
            // Switching floors rebinds all UI slots. Resolve both references again on release.
            if (source == target || !CanDrag(source) || !CanDrag(target)) return false;
            var first = LibraryModel.Instance.GetFloor(source.OwnerSephirah);
            var second = LibraryModel.Instance.GetFloor(target.OwnerSephirah);
            if (first == null || second == null) return false;
            try
            {
                // GetUnitDataList returns an allocated copy. Resolve indices only on drop.
                var roster = first.GetUnitDataList();
                var other = first == second ? roster : second.GetUnitDataList();
                return Exchange(first, roster.IndexOf(source), second, other.IndexOf(target), SwapSave.Write);
            }
            catch (Exception error)
            {
                Debug.LogError("[BEPFTU.SwapLibrarian] " + error);
                return false;
            }
        }

        private static UnitDataModel Assistant(LibraryFloorModel floor, int index)
        {
            if (floor == null || index <= 0 || index >= floor.GetOpendUnitCount()) return null;
            var unit = floor.GetUnitDataList()[index];
            return unit?.defaultBook?.ClassInfo != null && unit.customizeData != null &&
                !unit.isSephirah && unit.OwnerSephirah == floor.Sephirah ? unit : null;
        }

        internal static bool Exchange(LibraryFloorModel first, int a, LibraryFloorModel second, int b, Func<bool> save)
        {
            var source = Assistant(first, a);
            var target = Assistant(second, b);
            if (source == null || target == null || source == target) return false;

            // The native loader restores each roster entry into its destination floor's
            // default page class. Keep the page object, its decks and its attributions.
            var sourcePage = source.defaultBook.ClassInfo;
            var targetPage = target.defaultBook.ClassInfo;
            var sourceFace = source.customizeData.specialCustomID;
            var targetFace = target.customizeData.specialCustomID;
            bool committed = false;
            try
            {
                if (first != second)
                {
                    Move(source, second.Sephirah, targetPage, sourceFace == sourcePage.id ? targetPage.id : sourceFace);
                    Move(target, first.Sephirah, sourcePage, targetFace == targetPage.id ? sourcePage.id : targetFace);
                }
                // Swap the complete models. Books, gifts and history retain their owner links.
                first.SetUnitData(a, target);
                second.SetUnitData(b, source);
                committed = save();
                return committed;
            }
            finally
            {
                if (!committed)
                {
                    first.SetUnitData(a, source);
                    second.SetUnitData(b, target);
                    if (first != second)
                    {
                        Move(source, first.Sephirah, sourcePage, sourceFace);
                        Move(target, second.Sephirah, targetPage, targetFace);
                    }
                }
            }
        }

        private static void Move(UnitDataModel unit, SephirahType floor, BookXmlInfo page, LorId face)
        {
            Owner(unit) = floor;
            unit.customizeData.specialCustomID = face;
            if (unit.defaultBook.ClassInfo != page) SetPage(unit.defaultBook, page);
        }
    }
}
