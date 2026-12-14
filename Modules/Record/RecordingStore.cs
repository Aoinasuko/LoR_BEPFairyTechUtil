using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace BEPFTU.Record
{
    // Videos must stay out of LoR's save backups. Keep the draft on the same
    // volume so committing even a very long reception is just a rename.
    internal sealed class RecordingStore
    {
        internal const string NameFormat = "yyyyMMdd_HHmmss_fff";
        internal static string Root
        {
            get
            {
                var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                if (string.IsNullOrEmpty(videos))
                    videos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Videos");
                return Directory.CreateDirectory(Path.Combine(videos, "B.E.P Fairy Tech Util", "Record")).FullName;
            }
        }

        internal readonly string Draft;
        internal readonly string Destination;
        private readonly string directory;

        internal RecordingStore(string root, DateTime start)
        {
            directory = Directory.CreateDirectory(Path.Combine(root, ".pending")).FullName;
            Draft = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".mp4");
            Destination = Path.Combine(root, start.ToString(NameFormat, CultureInfo.InvariantCulture) + ".mp4");
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetDiskFreeSpaceEx(string path, out ulong available, out ulong total, out ulong free);

        internal static bool EnoughSpace(ulong available) => available >= 100UL * 1024 * 1024 * 1024;

        internal bool HasSpace()
        {
            if (!GetDiskFreeSpaceEx(directory, out var available, out _, out _))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            return EnoughSpace(available);
        }

        internal void Save()
        {
            string from = Path.ChangeExtension(Draft, ".jpg");
            string to = Path.ChangeExtension(Destination, ".jpg");
            File.Move(from, to);
            try { File.Move(Draft, Destination); }
            catch
            {
                File.Move(to, from);
                throw;
            }
        }

        internal void Discard()
        {
            foreach (var path in new[] { Draft, Path.ChangeExtension(Draft, ".jpg") })
            {
                try { File.Delete(path); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
