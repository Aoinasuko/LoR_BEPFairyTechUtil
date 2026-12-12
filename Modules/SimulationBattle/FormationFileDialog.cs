using System;
using System.IO;
using System.Runtime.InteropServices;

namespace BEPFTU.SimulationBattle
{
    internal static class FormationFileDialog
    {
        // The Windows common dialog supports the game's Mono runtime without adding UI assemblies.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileName
        {
            internal int Size;
            internal IntPtr Owner, Instance, Filter, CustomFilter;
            internal int MaxCustomFilter, FilterIndex;
            internal IntPtr File;
            internal int MaxFile;
            internal IntPtr FileTitle;
            internal int MaxFileTitle;
            internal string InitialDirectory, Title;
            internal int Flags;
            internal ushort FileOffset, FileExtension;
            internal string DefaultExtension;
            internal IntPtr CustomData, Hook, Template, Reserved;
            internal int ReservedFlags, FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool GetSaveFileNameW(ref FileName dialog);
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool GetOpenFileNameW(ref FileName dialog);
        [DllImport("comdlg32.dll")]
        private static extern int CommDlgExtendedError();
        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        private static string lastDirectory;

        internal static string Choose(bool save, SephirahType floor = SephirahType.None)
        {
            const int capacity = 32768;
            string extension = FormationShare.Text("模擬戦の編成", "Floor formation");
            var filter = Marshal.StringToHGlobalUni(extension + " (*.lorformation.xml)\0*.lorformation.xml\0XML (*.xml)\0*.xml\0\0");
            var buffer = Marshal.AllocHGlobal(capacity * sizeof(char));
            try
            {
                var initial = new char[capacity];
                if (save)
                {
                    string filename = floor + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".lorformation.xml";
                    filename.CopyTo(0, initial, 0, filename.Length);
                }
                Marshal.Copy(initial, 0, buffer, capacity);
                var dialog = new FileName
                {
                    Size = Marshal.SizeOf(typeof(FileName)), Owner = GetActiveWindow(),
                    Filter = filter, FilterIndex = 1, File = buffer, MaxFile = capacity, DefaultExtension = "lorformation.xml",
                    InitialDirectory = lastDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    Title = save ? FormationShare.Text("編成のエクスポート", "Export formation") : FormationShare.Text("編成のインポート", "Import formation"),
                    // Explorer dialog, existing parent directory, preserve game's working directory;
                    // confirm overwrites on save, require an existing file on open.
                    Flags = 0x80000 | 0x800 | 0x8 | (save ? 0x2 : 0x1000)
                };
                bool selected = save ? GetSaveFileNameW(ref dialog) : GetOpenFileNameW(ref dialog);
                if (!selected)
                {
                    int error = CommDlgExtendedError();
                    if (error != 0) throw new InvalidOperationException(FormationShare.Text("ファイル選択を開けませんでした。", "Could not open the file dialog.") + " (0x" + error.ToString("X") + ")");
                    return null;
                }
                var path = Marshal.PtrToStringUni(buffer);
                lastDirectory = Path.GetDirectoryName(path);
                return path;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
                Marshal.FreeHGlobal(filter);
            }
        }
    }
}
