using System;
using System.IO;
using GameSave;

namespace BEPFTU.Base
{
    public static class ModPaths
    {
        public const string PackageId = "bep.fairytechutil";
        public static string ModRoot { get; } = new FileInfo(typeof(ModPaths).Assembly.Location).Directory.Parent.Parent.FullName;

        internal static string FileName(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "." || value == ".." ||
                value != Path.GetFileName(value) || value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("Invalid file name: " + value);
            return value;
        }

        public static string SaveFolder(string feature)
        {
            return Directory.CreateDirectory(Path.Combine(SaveManager.savePath, "B.E.P Fairy Tech Util", FileName(feature))).FullName;
        }

        public static void LegacyCopy(string sourceFile, string feature, string destinationFileName)
        {
            if (File.Exists(sourceFile)) CopyMissing(sourceFile, Path.Combine(SaveFolder(feature), FileName(destinationFileName)));
        }

        internal static void Migrate(string feature, string oldFolder)
        {
            string target = SaveFolder(feature);
            string source = Path.Combine(SaveManager.savePath, oldFolder);
            if (!Directory.Exists(source)) return;
            string marker = Path.Combine(SaveFolder("Base"), "migrated-" + feature + ".v1");
            if (File.Exists(marker)) return;
            CopyTree(new DirectoryInfo(source), target);
            using (File.Open(marker, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read)) { }
        }

        private static void CopyTree(DirectoryInfo source, string destination)
        {
            if ((source.Attributes & FileAttributes.ReparsePoint) != 0) return;
            Directory.CreateDirectory(destination);
            foreach (var file in source.GetFiles())
                if ((file.Attributes & FileAttributes.ReparsePoint) == 0 &&
                    !file.Extension.Equals(".tmp", StringComparison.OrdinalIgnoreCase) &&
                    !file.Extension.Equals(".lock", StringComparison.OrdinalIgnoreCase))
                    CopyMissing(file.FullName, Path.Combine(destination, file.Name));
            foreach (var directory in source.GetDirectories())
                CopyTree(directory, Path.Combine(destination, directory.Name));
        }

        private static void CopyMissing(string source, string destination)
        {
            if (File.Exists(destination)) return;
            var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(source, temporary);
                try { File.Move(temporary, destination); }
                catch (IOException) when (File.Exists(destination)) { }
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
