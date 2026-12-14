using System;
using System.IO;
using System.Text;
using System.Threading;
using BEPFTU.Record;
using static Program;

internal static class RecordChecks
{
    internal static void Run(string package)
    {
        const ulong threshold = 100UL << 30;
        Require(RecordingStore.EnoughSpace(threshold) && !RecordingStore.EnoughSpace(threshold - 1),
            "Stop below 100 GB, not at the boundary.");
        string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "BEPFTU record " + Guid.NewGuid().ToString("N"))).FullName;
        string exe = Path.Combine(package, "Features", "Record", "RecordEncoder.exe");
        try
        {
            var store = new RecordingStore(root, new DateTime(2026, 12, 14, 11, 12, 13, 456));
            var denied = new EncodingSession(store, exe, 320, 180, 48000, () => false);
            Require(denied.LowSpace && !File.Exists(store.Draft), "Low disk space must prevent recording.");

            var clip = new EncodingSession(store, exe, 320, 180, 48000, () => true);
            clip.Audio.Push(new[] { -1f, 1f, .5f, -.5f }, 2);
            clip.Submit(clip.Rent(), 0);
            clip.Submit(clip.Rent(), TimeSpan.TicksPerSecond / 15);
            clip.Finish();
            Require(SpinWait.SpinUntil(() => clip.Complete, 15000) && clip.Error == null, "MP4 failed: " + clip.Error);
            Require(File.Exists(store.Draft) && Directory.GetFiles(root, "*.mp4").Length == 0, "Unsaved clip appeared in gallery.");
            clip.Save();
            clip.Discard();
            var saved = Path.Combine(root, "20261214_111213_456.mp4");
            var content = Encoding.ASCII.GetString(File.ReadAllBytes(saved));
            Require(content.Contains("ftyp") && content.Contains("avc1") && content.Contains("mp4a") &&
                new FileInfo(Path.ChangeExtension(saved, ".jpg")).Length > 0, "Missing MP4 streams or thumbnail.");

            var unsaved = new EncodingSession(store, exe, 320, 180, 0, () => true);
            unsaved.Submit(unsaved.Rent(), 0);
            unsaved.Finish();
            Require(SpinWait.SpinUntil(() => unsaved.Complete, 15000) && unsaved.Error == null &&
                File.Exists(store.Draft), "Video-only recording failed.");
            unsaved.Discard();
            Require(!File.Exists(store.Draft) && !File.Exists(Path.ChangeExtension(store.Draft, ".jpg"))
                && File.Exists(saved), "Leaving results without saving must discard only the new draft.");

            int checks = 0;
            var aborted = new EncodingSession(store, exe, 320, 180, 0, () => ++checks == 1);
            aborted.Submit(aborted.Rent(), 0);
            Require(EncodingSession.CheckIntervalMs == 3000 && SpinWait.SpinUntil(() => aborted.Complete, 9000)
                && aborted.LowSpace && checks == 2 && !File.Exists(store.Draft) &&
                !File.Exists(Path.ChangeExtension(store.Draft, ".jpg")) && File.Exists(saved),
                "A disk abort must remove only its draft at the next three-second check.");
            Console.WriteLine("PASS recording threshold, forced stop, MP4/AAC, thumbnail and explicit save.");
        }
        finally { Directory.Delete(root, true); }
    }
}
