using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using GameSave;
using UnityEngine;

namespace BEPFTU.SimulationBattle
{
    public sealed class WorkerPlayer : MonoBehaviour
    {
        private string session;
        private Process parent;
        private int last;
        public static void Boot()
        {
            string path = Environment.GetEnvironmentVariable("BEP_SPARRING_SESSION");
            if (string.IsNullOrEmpty(path) || !File.Exists(Path.Combine(path, "environment.xml"))) { Application.Quit(); return; }
            UnityEngine.Debug.Log("[BEPFTU.SimulationBattle.Trial] Starting hand trials");
            var host = new GameObject("Sparring hand trials").AddComponent<WorkerPlayer>();
            host.session = path;
            try
            {
                host.parent = Process.GetProcessById(int.Parse(Environment.GetEnvironmentVariable("BEP_SPARRING_PARENT")));
                Application.runInBackground = true;
                Application.targetFrameRate = 90;
                var warnings = new List<string>();
                Singleton<SaveManager>.Instance.SetSaveEnable(false);
                WorkerEnvironment.Load(WorkerEnvironment.Read(Path.Combine(path, "environment.xml")), warnings);
                UnityEngine.Debug.Log("[BEPFTU.SimulationBattle.Trial] Loaded patches");
                WorkerCatalog.Initialize(File.ReadAllBytes(Path.Combine(path, "catalog.bin")));
                if (warnings.Count != 0) File.WriteAllLines(Path.Combine(path, "environment-warnings.txt"), warnings);
                File.WriteAllText(Path.Combine(path, "booted"), "");
            }
            catch (Exception ex)
            {
                Publish(path, "boot-error", System.Text.Encoding.UTF8.GetBytes(ex.ToString()));
                Application.Quit();
            }
        }

        private void Update()
        {
            if (parent == null || parent.HasExited || File.Exists(Path.Combine(session, "stop"))) { Application.Quit(); return; }
            // Each snapshot, request and result is published only when its producing stream is closed.
            int next = last + 1;
            string inputPath = Path.Combine(session, "request-" + next);
            if (!File.Exists(inputPath)) return;
            last = next;
            try
            {
                var snapshot = File.ReadAllBytes(Path.Combine(session, "snapshot-" + next));
                byte[] request = File.ReadAllBytes(inputPath);
                var timer = Stopwatch.StartNew();
                var batch = new TrialSnapshot.Batch(snapshot);
                byte[] result = HandTrialRunner.Run(batch.Reset, request);
                UnityEngine.Debug.Log("[BEPFTU.SimulationBattle.Trial] Tested batch in " + timer.ElapsedMilliseconds + " ms");
                Publish(session, "result-" + next, result);
            }
            catch (Exception ex) { Publish(session, "error-" + next, System.Text.Encoding.UTF8.GetBytes(ex.ToString())); }
            finally { WorkerGraph.ReleaseViews(); }
        }

        private static void Publish(string directory, string name, byte[] bytes)
        {
            string dest = Path.Combine(directory, name);
            File.WriteAllBytes(dest + ".tmp", bytes);
            File.Move(dest + ".tmp", dest);
        }
    }
}
