using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace BEPFTU.Record
{
    // Unity never waits for the codec or writes video on the render thread.
    // A fixed pool bounds memory even if the encoder cannot keep up.
    internal sealed class EncodingSession
    {
        internal const int Fps = 30;
        internal const int CheckIntervalMs = 3000;
        internal readonly AudioBuffer Audio;
        internal readonly Stopwatch Clock = new Stopwatch();
        private readonly RecordingStore store;
        private readonly Func<bool> hasSpace;
        private readonly Process encoder;
        private readonly Queue<byte[]> free = new Queue<byte[]>();
        private readonly Queue<Frame> pending = new Queue<Frame>();
        private readonly Timer monitor;
        private long endTime = -1, lastTime = -1;
        private bool discarded;
        internal volatile bool Complete;
        internal volatile bool LowSpace;
        internal volatile Exception Error;

        private struct Frame
        {
            internal byte[] Pixels;
            internal long Time;
        }

        internal EncodingSession(RecordingStore store, string executable, int width, int height, int rate,
            Func<bool> hasSpace = null)
        {
            this.store = store;
            this.hasSpace = hasSpace ?? store.HasSpace;
            if (!this.hasSpace()) { LowSpace = true; return; }
            for (int i = 0; i < 4; i++) free.Enqueue(new byte[width * height * 4]);
            if (rate != 0) Audio = new AudioBuffer(Clock, rate);
            encoder = new Process
            {
                StartInfo = new ProcessStartInfo(executable,
                    $"\"{store.Draft}\" {width} {height} {Fps} {rate}")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardError = true
                }
            };
            Clock.Start();
            monitor = new Timer(CheckSpace, null, CheckIntervalMs, CheckIntervalMs);
            new Thread(Run) { IsBackground = true, Name = "BEPFTU.Record" }.Start();
        }

        internal byte[] Rent()
        {
            lock (pending)
                return discarded || endTime >= 0 || free.Count == 0 ? null : free.Dequeue();
        }

        internal void Submit(byte[] pixels, long ticks)
        {
            lock (pending)
            {
                if (discarded || endTime >= 0 || ticks <= lastTime) { free.Enqueue(pixels); return; }
                pending.Enqueue(new Frame { Pixels = pixels, Time = lastTime < 0 ? 0 : ticks });
                lastTime = ticks;
                Monitor.Pulse(pending);
            }
        }

        private void CheckSpace(object unused)
        {
            // The game may block during scene loading. Monitor the actual
            // destination independently of Unity time and of the pipe writer.
            bool available;
            Exception failure = null;
            try { available = hasSpace(); }
            catch (Exception e) { available = false; failure = e; }
            if (available) return;
            lock (pending)
            {
                if (endTime >= 0 || Complete) return;
                if (failure != null) Error = failure;
                else LowSpace = true;
                Discard();
            }
        }

        internal void Finish()
        {
            lock (pending)
            {
                if (endTime >= 0) return;
                endTime = Clock.Elapsed.Ticks;
                monitor?.Dispose();
                Monitor.Pulse(pending);
            }
        }

        internal void Save()
        {
            if (!Complete || Error != null || LowSpace) throw new InvalidOperationException();
            store.Save();
        }

        internal void Discard()
        {
            lock (pending)
            {
                discarded = true;
                Finish();
            }
            if (Complete) store.Discard();
            else Terminate();
        }

        private void Terminate()
        {
            try { if (encoder != null && !encoder.HasExited) encoder.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        private void Run()
        {
            try
            {
                encoder.Start();
                // Do not write a text preamble on this binary pipe.
                var writer = new BinaryWriter(encoder.StandardInput.BaseStream);
                while (true)
                {
                    Frame frame;
                    lock (pending)
                    {
                        while (!discarded && pending.Count == 0 && endTime < 0)
                        {
                            Monitor.Wait(pending, 1000);
                            if (encoder.HasExited) throw new IOException(encoder.StandardError.ReadToEnd());
                        }
                        if (discarded) return;
                        if (pending.Count == 0) break;
                        frame = pending.Dequeue();
                    }
                    Audio?.WriteUntil(writer, frame.Time);
                    writer.Write((byte)1);
                    writer.Write(frame.Time);
                    writer.Write(frame.Pixels);
                    lock (pending) free.Enqueue(frame.Pixels);
                }
                Audio?.WriteUntil(writer, endTime);
                writer.Write((byte)0);
                writer.Flush();
                if (!encoder.WaitForExit(30000)) throw new TimeoutException("Finalizing MP4");
                if (encoder.ExitCode != 0) throw new IOException(encoder.StandardError.ReadToEnd());
            }
            catch (Exception e) { Error = e; }
            finally
            {
                monitor.Dispose();
                Terminate();
                try { encoder.WaitForExit(3000); }
                catch (InvalidOperationException) { }
                encoder.Dispose();
                lock (pending)
                {
                    if (discarded || Error != null) store.Discard();
                    Complete = true;
                }
            }
        }
    }
}
