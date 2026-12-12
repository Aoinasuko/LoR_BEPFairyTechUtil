using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using UnityEngine;
using BEPFTU.Base;

namespace BEPFTU.SimulationBattle
{
    internal static class TrialWorkerClient
    {
        private static XmlElement env;
        private static string session, failure;
        private static Task<Process> launch;
        private static Process child;
        private static int generation;
        private static float started;
        private static bool pending;

        internal static void Warmup()
        {
            if (session != null || failure != null) return;
            try
            {
                env = WorkerEnvironment.Capture();
                session = Path.Combine(Path.GetTempPath(),"BEPFTU.SimulationBattle","Sessions",Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(session);
                env.OwnerDocument.Save(Path.Combine(session,"environment.xml"));
                using (var f = File.Create(Path.Combine(session, "catalog.bin")))
                    WorkerCatalog.Capture(f);
                string mod = Path.Combine(ModPaths.ModRoot, "Features", "SimulationBattle");
                string game = Directory.GetParent(Application.dataPath).FullName;
                var harmony = typeof(HarmonyLib.Harmony).Assembly;
                var location = env.Children("assembly").FirstOrDefault(
                    e => e.GetAttribute("name") == harmony.FullName)?.GetAttribute("path");
                if (string.IsNullOrEmpty(location)) throw new FileNotFoundException("Could not locate the loaded Harmony assembly.");
                string[] dependencies = Directory.GetFiles(Path.GetDirectoryName(location),"*.dll")
                    .Where(p => Path.GetFileName(p) == "0Harmony.dll" || Path.GetFileName(p).StartsWith("Mono",StringComparison.Ordinal)).ToArray();
                // Unity resolves the feature's Base reference before WorkerPlayer installs
                // the resolver for the other active modules.
                File.WriteAllLines(Path.Combine(session,"patch-libraries"),
                    dependencies.Concat(new[] { typeof(ModPaths).Assembly.Location }));
                string key = game + "|" + typeof(TrialWorkerClient).Module.ModuleVersionId + "|" + typeof(StageController).Module.ModuleVersionId +
                    "|" + typeof(ModPaths).Module.ModuleVersionId + "|" + harmony.ManifestModule.ModuleVersionId +
                    "|" + File.GetLastWriteTimeUtc(Path.Combine(mod,"Worker","PrepareWorker.exe")).Ticks;
                var workSession = session;
                launch = Task.Run(() => StartWorker(game,mod,key,workSession));
            }
            catch (Exception e) { failure = "Worker setup: " + e; }
        }

        internal static void Begin(BattleUnitModel actor, byte[] request)
        {
            if (pending) Stop();
            Warmup();
            pending = true;
            started = Time.realtimeSinceStartup;
            generation++;
            if (failure != null) return;
            try
            {
                var omissions = new List<string>();
                byte[] battle = TrialSnapshot.Capture(actor, env, omissions);
                if (omissions.Count != 0) File.WriteAllLines(Path.Combine(session, "omissions.txt"), omissions);
                File.WriteAllBytes(Path.Combine(session, "snapshot-" + generation), battle);
                string input = Path.Combine(session, "request-" + generation);
                File.WriteAllBytes(input + ".tmp", request);
                File.Move(input + ".tmp", input);
            }
            catch (Exception error) { failure = "Battle snapshot: " + error; }
        }

        internal static bool TryRead(out byte[] result, out string error)
        {
            result = null; error = null;
            if (!pending) return false;
            try
            {
                if (failure != null) throw new IOException(failure);
                if (launch != null && launch.IsCompleted) { child = launch.GetAwaiter().GetResult(); launch = null; }
                foreach (var file in new[] { "boot-error", "error-" + generation })
                {
                    string path = Path.Combine(session, file);
                    if (File.Exists(path)) throw new IOException(File.ReadAllText(path));
                }
                string output = Path.Combine(session, "result-" + generation);
                if (File.Exists(output))
                {
                    result = File.ReadAllBytes(output);
                    foreach (string kind in new[] { "result-", "snapshot-", "request-" }) File.Delete(Path.Combine(session, kind + generation));
                    pending = false;
                    return true;
                }
                if (child != null && child.HasExited) throw new IOException("Trial player exited (" + child.ExitCode + ").");
                if (Time.realtimeSinceStartup - started > 60f) throw new TimeoutException("Trial player did not finish within 60 seconds.");
                return false;
            }
            catch (Exception ex)
            {
                error = ex.ToString();
                Stop();
                return true;
            }
        }

        internal static void Stop()
        {
            string folder = session;
            var launching = launch;
            var process = child;
            env = null; session = null; failure = null; launch = null; child = null;
            pending = false; generation = 0;
            if (folder == null) return;
            try { File.WriteAllText(Path.Combine(folder, "stop"), ""); } catch (IOException) { }
            Task.Run(() =>
            {
                try
                {
                    if (launching != null) process = launching.GetAwaiter().GetResult();
                    if (process != null && !process.HasExited && !process.WaitForExit(2500)) { process.Kill(); process.WaitForExit(2500); }
                }
                catch (Exception) { /* A failed or already closed trial player still needs its input files removed. */ }
                finally
                {
                    process?.Dispose();
                    foreach (string pattern in new[] { "snapshot-*", "request-*", "result-*", "catalog.bin", "environment.xml", "patch-libraries" })
                    {
                        try { foreach (var path in Directory.GetFiles(folder, pattern)) File.Delete(path); } catch (IOException) { }
                    }
                }
            });
        }

        private static string Quote(string path) { return "\"" + path.Replace("\"","") + "\""; }
        private static Process StartWorker(string game, string mod, string key, string session)
        {
            string hash;
            using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-","").Substring(0,24);
            var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BEPFTU.SimulationBattle","Runtime");
            Directory.CreateDirectory(cache);
            string runtime = Path.Combine(cache,hash);
            using (var mutex = new Mutex(false,"BEPFTU.SimulationBattle-"+hash))
            {
                try { if (!mutex.WaitOne(TimeSpan.FromSeconds(60))) throw new IOException("Worker setup timed out"); }
                catch (AbandonedMutexException) { }
                try
                {
                    if (!File.Exists(Path.Combine(runtime,"ready")))
                    {
                        string staging = runtime+"-"+Guid.NewGuid().ToString("N");
                        var setup = new ProcessStartInfo(Path.Combine(mod,"Worker","PrepareWorker.exe"),
                            string.Join(" ",new[]{game,staging,mod,Path.Combine(session,"patch-libraries")}.Select(Quote).ToArray()))
                        { UseShellExecute=false, CreateNoWindow=true, RedirectStandardError=true };
                        using (var process=Process.Start(setup))
                        {
                            string error=process.StandardError.ReadToEnd(); process.WaitForExit();
                            if (process.ExitCode!=0) throw new IOException("Worker setup: "+error);
                        }
                        Directory.Move(staging,runtime);
                    }
                }
                finally { mutex.ReleaseMutex(); }
            }
            if (File.Exists(Path.Combine(session,"stop"))) return null;
            var info = new ProcessStartInfo(Path.Combine(runtime,"SparWorker.exe"),
                "-batchmode -nographics -nosound -logFile " + Quote(Path.Combine(session,"worker.log")))
            { WorkingDirectory=runtime, UseShellExecute=false, CreateNoWindow=true, WindowStyle=ProcessWindowStyle.Hidden };
            info.EnvironmentVariables["BEP_SPARRING_SESSION"]=session;
            info.EnvironmentVariables["BEP_SPARRING_PARENT"]=Process.GetCurrentProcess().Id.ToString();
            return Process.Start(info);
        }

    }
}
