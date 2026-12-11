using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace InscribedReceptions
{
    internal static class ChallengeRecord
    {
        internal static int Best { get; private set; }
        private static string FilePath => Path.Combine(BEPFTU.Base.ModPaths.SaveFolder("PageAppend"), "EndlessInscriptions.best");

        internal static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    Best = int.Parse(File.ReadAllText(FilePath), NumberStyles.None, CultureInfo.InvariantCulture);
                    return;
                }
                // The original challenge tracked one record for all slots in Unity PlayerPrefs.
                int legacy = PlayerPrefs.GetInt(Entry.PackageId + ".best", 0);
                if (legacy > 0) Save(legacy);
            }
            catch (Exception ex) when (IsStorageError(ex) || ex is FormatException || ex is OverflowException)
            {
                Debug.LogWarning("[InscribedReceptions] Cannot read the challenge record: " + ex.Message);
            }
        }

        internal static void Save(int wins)
        {
            Best = Math.Max(Best, wins);
            try
            {
                string path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temporary, Best.ToString(CultureInfo.InvariantCulture));
                    if (File.Exists(path)) File.Replace(temporary, path, null);
                    else File.Move(temporary, path);
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
            catch (Exception ex) when (IsStorageError(ex))
            {
                Debug.LogWarning("[InscribedReceptions] Cannot save the challenge record: " + ex.Message);
            }
        }

        private static bool IsStorageError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException;
    }
}
