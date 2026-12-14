using System;
using System.Globalization;
using System.IO;
using BEPFTU.Base;
using UnityEngine;

namespace BEPFTU.BattlePageDescSize
{
    internal static class SizeSettings
    {
        // Keep the slider and the on-disk value in tenths, independent of locale.
        internal const int Min = 10, Default = 10, Max = 20;
        internal static int Tenths { get; private set; } = Default;
        internal static float Scale => Tenths / 10f;
        private static string FilePath => Path.Combine(ModPaths.SaveFolder("BattlePageDescSize"), "Scale.txt");

        internal static int Parse(string text) =>
            int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) &&
            value >= Min && value <= Max ? value : Default;

        internal static void Load()
        {
            Tenths = Default;
            try
            {
                string path = FilePath;
                if (File.Exists(path)) Tenths = Parse(File.ReadAllText(path));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[BEPFTU.BattlePageDescSize] Could not read scale. " + e.Message);
            }
        }

        internal static bool TrySave(int tenths)
        {
            if (tenths < Min || tenths > Max) return false;
            try
            {
                string path = FilePath;
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temp, tenths.ToString(CultureInfo.InvariantCulture));
                    if (File.Exists(path)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
                Tenths = tenths;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[BEPFTU.BattlePageDescSize] Could not save scale. " + e.Message);
                return false;
            }
        }
    }
}
