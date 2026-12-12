using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace BEPFTU.SimulationBattle
{
    internal static class PrepareWorker
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateHardLink(string path, string existing, IntPtr reserved);

        // The target is a newly created, private workspace. Never write through a link
        // to an installed file. Only link immutable game assets; copy all managed code.
        private static void Copy(string src, string dst, bool asset = false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (!asset || !CreateHardLink(dst, src, IntPtr.Zero)) File.Copy(src, dst);
        }

        private static void Tree(string src, string dst)
        {
            foreach (string path in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                Copy(path, Path.Combine(dst, path.Substring(src.Length + 1)));
        }

        private static void Profile(byte[] settings, string original, string alias)
        {
            var bytes = Encoding.UTF8.GetBytes(original);
            var replacement = Encoding.ASCII.GetBytes(alias.PadRight(bytes.Length, 'x').Substring(0, bytes.Length));
            int count = 0;
            for (int i = 4; i <= settings.Length - bytes.Length; i++)
            {
                if (settings[i] != bytes[0] || BitConverter.ToInt32(settings, i - 4) != bytes.Length) continue;
                int j = 1;
                while (j < bytes.Length && settings[i + j] == bytes[j]) j++;
                if (j != bytes.Length) continue;
                Array.Copy(replacement, 0, settings, i, bytes.Length);
                count++;
            }
            if (count != 1) throw new InvalidDataException("Could not isolate Unity player profile");
        }

        public static int Main(string[] args)
        {
            try
            {
                string game = Path.GetFullPath(args[0]), runtime = Path.GetFullPath(args[1]);
                string mod = Path.GetFullPath(args[2]);
                // The host supplies a fresh child of its cache, never an existing game.
                if (Directory.Exists(runtime)) throw new IOException("Worker path already exists");
                Directory.CreateDirectory(runtime);
                string src = Path.Combine(game, "LibraryOfRuina_Data");
                string dst = Path.Combine(runtime, "SparWorker_Data");
                string managed = Path.Combine(dst, "Managed");
                Copy(Path.Combine(game, "LibraryOfRuina.exe"), Path.Combine(runtime, "SparWorker.exe"));
                Copy(Path.Combine(game, "UnityPlayer.dll"), Path.Combine(runtime, "UnityPlayer.dll"));
                if (File.Exists(Path.Combine(game,"steam_appid.txt")))
                    Copy(Path.Combine(game,"steam_appid.txt"),Path.Combine(runtime,"steam_appid.txt"));
                else if (Environment.GetEnvironmentVariable("SteamAppId") == "1256670")
                    File.WriteAllText(Path.Combine(runtime,"steam_appid.txt"),"1256670");
                Tree(Path.Combine(game, "MonoBleedingEdge"), Path.Combine(runtime, "MonoBleedingEdge"));
                Tree(Path.Combine(src, "Resources"), Path.Combine(dst, "Resources"));
                foreach (string dll in Directory.GetFiles(Path.Combine(src, "Managed"), "*.dll"))
                    if (!Path.GetFileName(dll).Equals("Assembly-CSharp.dll", StringComparison.OrdinalIgnoreCase))
                        Copy(dll, Path.Combine(managed, Path.GetFileName(dll)));
                // A new match may start while the previous player shuts down. Each worker
                // owns a separate session directory and must not activate an older instance.
                File.WriteAllLines(Path.Combine(dst, "boot.config"), File.ReadAllLines(Path.Combine(src, "boot.config"))
                    .Where(line => !line.StartsWith("single-instance=", StringComparison.OrdinalIgnoreCase)));
                foreach (string name in new[]{"globalgamemanagers.assets", "globalgamemanagers.assets.resS",
                    "level0", "sharedassets0.assets"})
                    Copy(Path.Combine(src, name), Path.Combine(dst, name), true);
                // The worker only opens the bootstrap scene. Battle models and XML data
                // are transferred from the running game, so no multi-GB artwork is copied.
                var names = File.ReadAllLines(Path.Combine(src, "app.info"));
                var settings = File.ReadAllBytes(Path.Combine(src, "globalgamemanagers"));
                string company = "BEP Sparring".PadRight(names[0].Length, 'x').Substring(0, names[0].Length);
                string product = "SparWorker".PadRight(names[1].Length, 'x').Substring(0, names[1].Length);
                Profile(settings, names[0], company);
                Profile(settings, names[1], product);
                File.WriteAllBytes(Path.Combine(dst, "globalgamemanagers"), settings);
                File.WriteAllLines(Path.Combine(dst, "app.info"), new[]{company,product});
                string plugin = Path.Combine(mod, "BEPFTU.SimulationBattle.dll");
                Copy(plugin, Path.Combine(managed, Path.GetFileName(plugin)));
                // Resolve the installed patch library in exactly the live game's version.
                foreach (string path in File.ReadAllLines(args[3]))
                {
                    string dest = Path.Combine(managed, Path.GetFileName(path));
                    if (!File.Exists(dest)) Copy(path, dest);
                }
                if (!File.Exists(Path.Combine(managed, "0Harmony.dll")))
                    throw new FileNotFoundException("Could not stage Harmony for hand trials.");
                using (var resolver = new DefaultAssemblyResolver())
                {
                resolver.AddSearchDirectory(Path.Combine(src, "Managed"));
                using (var gameModule = ModuleDefinition.ReadModule(Path.Combine(src, "Managed", "Assembly-CSharp.dll"), new ReaderParameters { AssemblyResolver = resolver }))
                using (var bridge = ModuleDefinition.ReadModule(plugin))
                {
                    var start = gameModule.GetType("BranchScene").Methods.Single(m => m.Name == "Start");
                    start.Body = new MethodBody(start);
                    var il = start.Body.GetILProcessor();
                    il.Emit(OpCodes.Call, gameModule.ImportReference(bridge.GetType("BEPFTU.SimulationBattle.WorkerPlayer").Methods.Single(m => m.Name == "Boot")));
                    il.Emit(OpCodes.Ret);
                    gameModule.Write(Path.Combine(managed, "Assembly-CSharp.dll"));
                }
                }
                File.WriteAllText(Path.Combine(runtime, "ready"), "");
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }
}
