using System;
using System.IO;
using BEPFTU.Base;
using UnityEngine;

namespace BEPLibraryShop
{
    internal static class ShopSettings
    {
        internal static bool NotifyReceptionPoints { get; private set; }
        private static string FilePath => Path.Combine(ModPaths.SaveFolder("Shop"), "NotifyReceptionPoints.txt");

        internal static void Load()
        {
            NotifyReceptionPoints = false;
            try
            {
                string path = FilePath;
                NotifyReceptionPoints = File.Exists(path) && bool.TryParse(File.ReadAllText(path), out var on) && on;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[B.E.P LibraryShop] Could not read notification setting: " + e.Message);
            }
        }

        internal static bool ToggleNotification()
        {
            try
            {
                bool next = !NotifyReceptionPoints;
                File.WriteAllText(FilePath, next.ToString());
                NotifyReceptionPoints = next;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[B.E.P LibraryShop] Could not save notification setting: " + e.Message);
                return false;
            }
        }
    }
}
