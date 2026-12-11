using System;
using System.Linq;
using UnityEngine;

namespace BEPSaveBattleFormation
{
    internal static class FormationController
    {
        internal const int MaxNameLength = 64;

        internal static FormationPreset GetSlot(int index)
        {
            try { return FormationStore.Get(LibraryModel.Instance.CustomStorage, index); }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveBattleFormation] Reading slot " + (index + 1) + ": " + ex);
                return new FormationPreset { Name = L10n.Get("UnreadableSlot") };
            }
        }

        internal static bool Save(int index, SephirahType floor, string name)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength)
            {
                Feedback.Show(L10n.Format("InvalidName", MaxNameLength));
                return false;
            }
            Action rollback = null;
            try
            {
                var preset = FormationEquipment.Capture(floor);
                if (preset.Members.Count == 0) throw new InvalidOperationException("No librarians on " + floor);
                preset.Name = name;
                preset.Floor = floor;
                rollback = FormationStore.Put(LibraryModel.Instance.CustomStorage, index, preset);
                GamePersistence.Save();
            }
            catch (Exception ex)
            {
                ReportFailure(ex, rollback);
                return false;
            }
            Feedback.Show(L10n.Get("Saved"));
            return true;
        }

        internal static void Load(int index, SephirahType floor)
        {
            ChangeEquipment((out Action rollback) =>
            {
                var preset = FormationStore.Get(LibraryModel.Instance.CustomStorage, index);
                if (preset == null) throw new InvalidOperationException("Empty slot " + (index + 1));
                var skipped = FormationEquipment.Apply(floor, preset, out rollback);
                if (skipped.Count == 0) return L10n.Get("Loaded");
                // The native alarm parses TMP tags. Display custom librarian names literally.
                var names = skipped.Select(name => name.Replace("<", "<noparse><</noparse>"));
                return L10n.Format("LoadPartial", string.Join(L10n.Get("NameSeparator"), names));
            });
        }

        internal static void Clear(SephirahType floor, bool all)
        {
            ChangeEquipment((out Action rollback) =>
                L10n.Get(FormationEquipment.Clear(floor, all, out rollback) ? "Cleared" : "Partial"));
        }

        private delegate string Change(out Action rollback);

        private static void ChangeEquipment(Change change)
        {
            string message;
            Action rollback = null;
            try
            {
                message = change(out rollback);
                if (rollback != null) GamePersistence.Save();
            }
            catch (Exception ex)
            {
                ReportFailure(ex, rollback);
                return;
            }
            Feedback.Show(message);
        }

        private static void ReportFailure(Exception error, Action rollback)
        {
            Debug.LogError("[SaveBattleFormation] " + error);
            try { rollback?.Invoke(); }
            catch (Exception restoreError) { Debug.LogError("[SaveBattleFormation] Rollback: " + restoreError); }
            Feedback.Show(L10n.Get("Failed"));
        }
    }
}
