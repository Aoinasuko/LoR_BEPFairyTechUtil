using System;
using System.IO;
using BEPFTU.Base;

namespace BEPFTU.SimulationBattle
{
    internal static class FormationFileDialog
    {
        private static string lastDirectory;

        internal static string Choose(bool save, SephirahType floor = SephirahType.None)
        {
            string extension = FormationShare.Text("模擬戦の編成", "Floor formation");
            string title = save ? FormationShare.Text("編成のエクスポート", "Export formation") : FormationShare.Text("編成のインポート", "Import formation");
            string filename = save ? floor + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".lorformation.xml" : null;
            string path = NativeFileDialog.Choose(title, extension + " (*.lorformation.xml)\0*.lorformation.xml\0XML (*.xml)\0*.xml\0\0",
                "lorformation.xml", lastDirectory, filename);
            if (path != null) lastDirectory = Path.GetDirectoryName(path);
            return path;
        }
    }
}
