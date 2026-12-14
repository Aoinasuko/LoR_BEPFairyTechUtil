using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace BEPFTU.Record
{
    // This component sits on the game's active listener. The mixer thread only
    // copies the game's output, never changes the samples or touches the pipe.
    internal sealed class GameAudio : MonoBehaviour
    {
        internal volatile AudioBuffer Buffer;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            Buffer?.Push(data, channels);
        }
    }

    internal sealed class AudioBuffer
    {
        private readonly Stopwatch clock;
        private readonly int rate;
        private readonly short[] stereo;
        private readonly byte[] packet;
        private long written, read;

        internal AudioBuffer(Stopwatch clock, int rate)
        {
            this.clock = clock;
            this.rate = rate;
            stereo = new short[rate * 4];
            packet = new byte[rate / 10 * 4];
        }

        private static short Pcm(float value) => (short)(Math.Min(1f, Math.Max(-1f, value)) * 32767f);

        internal void Push(float[] data, int channels)
        {
            if (channels <= 0) return;
            long now = clock.Elapsed.Ticks * rate / TimeSpan.TicksPerSecond;
            lock (stereo)
            {
                // Reanchor after a scene change, paused mixer or device reset.
                // Preserve ordinary buffer jitter without introducing gaps.
                if (Math.Abs(now - written) > rate / 10)
                {
                    Array.Clear(stereo, 0, stereo.Length);
                    written = now;
                }
                for (int i = 0; i + channels <= data.Length; i += channels)
                {
                    int index = (int)(written++ * 2 % stereo.Length);
                    stereo[index] = Pcm(data[i]);
                    stereo[index + 1] = channels == 1 ? stereo[index] : Pcm(data[i + 1]);
                }
            }
        }

        // Use the video clock even if the listener disappears. Insert silence
        // in missing intervals instead of letting the two tracks drift apart.
        internal void WriteUntil(BinaryWriter writer, long ticks)
        {
            long end = ticks * rate / TimeSpan.TicksPerSecond;
            while (read < end)
            {
                int frames = (int)Math.Min(packet.Length / 4, end - read);
                int count = frames * 4;
                Array.Clear(packet, 0, count);
                lock (stereo)
                {
                    long first = Math.Max(read, written - stereo.Length / 2);
                    long last = Math.Min(written, read + frames);
                    if (last > first)
                    {
                        int offset = (int)(first * 2 % stereo.Length) * 2;
                        int start = (int)(first - read) * 4;
                        int bytes = (int)(last - first) * 4;
                        int length = Math.Min(bytes, stereo.Length * 2 - offset);
                        Buffer.BlockCopy(stereo, offset, packet, start, length);
                        if (bytes > length) Buffer.BlockCopy(stereo, 0, packet, start + length, bytes - length);
                    }
                }
                writer.Write((byte)2);
                writer.Write(count);
                writer.Write(packet, 0, count);
                read += frames;
            }
        }
    }
}
