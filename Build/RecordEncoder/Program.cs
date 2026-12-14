using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using static BEPFTU.Record.MediaFoundation;

namespace BEPFTU.Record
{
    // A separate process keeps Media Foundation and its COM lifetime outside
    // Unity's Mono runtime. The parent owns the temporary MP4 and JPEG pair.
    internal static class Program
    {
        private const long Second = TimeSpan.TicksPerSecond;
        private const int BytesPerStereoSample = 4;

        [MTAThread]
        public static int Main(string[] args)
        {
            try
            {
                if (args.Length != 5) throw new ArgumentException("Expected output.mp4 width height fps audioRate");
                string file = Path.GetFullPath(args[0]);
                string thumbnail = Path.ChangeExtension(file, ".jpg");
                if (!string.Equals(Path.GetExtension(file), ".mp4", StringComparison.OrdinalIgnoreCase) ||
                    File.Exists(file) || File.Exists(thumbnail))
                    throw new IOException("Expected an unused MP4 and thumbnail path");
                int width = int.Parse(args[1]), height = int.Parse(args[2]);
                int fps = int.Parse(args[3]), rate = int.Parse(args[4]);
                if (width < 16 || height < 16 || width > 4096 || height > 4096 || (width | height) % 2 != 0 ||
                    fps < 1 || fps > 60 || (rate != 0 && rate != 44100 && rate != 48000))
                    throw new ArgumentException("Unsupported recording format");

                MFStartup(0x20070, 1); // MF_VERSION, MFSTARTUP_LITE
                IMFSinkWriter writer = null;
                try
                {
                    MFCreateSinkWriterFromURL(file, IntPtr.Zero, IntPtr.Zero, out writer);
                    int video = AddStream(writer, (type, input) => VideoFormat(type, input, width, height, fps));
                    int audio = rate == 0 ? -1 : AddStream(writer, (type, input) => AudioFormat(type, input, rate));
                    writer.BeginWriting();
                    using (var reader = new BinaryReader(Console.OpenStandardInput()))
                        Encode(reader, writer, video, audio, thumbnail, width, height, fps, rate);
                    writer.FinalizeFile();
                }
                finally
                {
                    if (writer != null) Marshal.ReleaseComObject(writer);
                    MFShutdown();
                }
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                return 1;
            }
        }

        private static int AddStream(IMFSinkWriter writer, Action<IMFMediaType, bool> format)
        {
            IMFMediaType encoded = null, raw = null;
            try
            {
                MFCreateMediaType(out encoded);
                format(encoded, false);
                writer.AddStream(encoded, out int stream);
                MFCreateMediaType(out raw);
                format(raw, true);
                writer.SetInputMediaType(stream, raw, IntPtr.Zero);
                return stream;
            }
            finally
            {
                if (encoded != null) Marshal.ReleaseComObject(encoded);
                if (raw != null) Marshal.ReleaseComObject(raw);
            }
        }

        private static void VideoFormat(IMFMediaType type, bool input, int width, int height, int fps)
        {
            type.SetGUID(MajorType, Video);
            type.SetGUID(Subtype, input ? Rgb32 : H264);
            type.SetUINT64(FrameSize, ((long)width << 32) | (uint)height);
            type.SetUINT64(FrameRate, ((long)fps << 32) | 1);
            type.SetUINT64(PixelAspectRatio, (1L << 32) | 1);
            type.SetUINT32(InterlaceMode, 2); // progressive
            if (input) type.SetUINT32(DefaultStride, width * 4); // top-down BGRA
            else type.SetUINT32(AvgBitrate, Math.Max(1_000_000, Math.Min(16_000_000, width * height * 5)));
        }

        private static void AudioFormat(IMFMediaType type, bool input, int rate)
        {
            type.SetGUID(MajorType, Audio);
            type.SetGUID(Subtype, input ? Pcm : Aac);
            type.SetUINT32(Channels, 2);
            type.SetUINT32(BitsPerSample, 16);
            type.SetUINT32(SampleRate, rate);
            type.SetUINT32(AvgBytesPerSecond, input ? rate * BytesPerStereoSample : 16000);
            if (input) type.SetUINT32(BlockAlignment, BytesPerStereoSample);
        }

        private static void Encode(BinaryReader reader, IMFSinkWriter writer, int video, int audio,
            string thumbnail, int width, int height, int fps, int rate)
        {
            var pixels = new byte[width * height * 4];
            var sound = new byte[rate / 10 * BytesPerStereoSample];
            long videoTime = -1, audioTime = 0, samples = 0;
            bool updatedThumbnail = false;
            // Process.StandardInput may emit a UTF-8 preamble when its text
            // writer is initialized by .NET Framework under a UTF-8 console.
            int packet = reader.ReadByte();
            if (packet == 0xef && reader.ReadByte() == 0xbb && reader.ReadByte() == 0xbf)
                packet = reader.ReadByte();
            for (;; packet = reader.ReadByte())
            {
                switch (packet)
                {
                    case 0:
                        if (videoTime < 0) throw new InvalidDataException("Recording contains no frames");
                        Write(writer, video, pixels, pixels.Length, videoTime, Math.Max(Second / fps, audioTime - videoTime));
                        return;
                    case 1:
                        // Wait for the next frame's timestamp so dropped frames
                        // extend the last picture instead of speeding up playback.
                        long next = reader.ReadInt64();
                        if (next <= videoTime) throw new InvalidDataException("Unordered video timestamps");
                        if (videoTime >= 0) Write(writer, video, pixels, pixels.Length, videoTime, next - videoTime);
                        ReadFully(reader, pixels, pixels.Length);
                        if (videoTime < 0 || (!updatedThumbnail && next >= 7 * Second))
                        {
                            Thumbnail(thumbnail, pixels, width, height);
                            updatedThumbnail = next >= 7 * Second;
                        }
                        videoTime = next;
                        break;
                    case 2:
                        int size = reader.ReadInt32();
                        if (audio < 0 || videoTime < 0 || size <= 0 || size > 1_048_576 || size % BytesPerStereoSample != 0)
                            throw new InvalidDataException("Invalid stereo PCM packet");
                        // Audio is sent up to the next frame time. During long
                        // loading stalls keep both streams advancing together as
                        // the sink writer throttles a stream that gets too far ahead.
                        while (size > 0)
                        {
                            int chunk = Math.Min(size, sound.Length);
                            ReadFully(reader, sound, chunk);
                            size -= chunk;
                            samples += chunk / BytesPerStereoSample;
                            long end = samples * Second / rate;
                            if (end - videoTime > Second / 2)
                            {
                                Write(writer, video, pixels, pixels.Length, videoTime, Second / 4);
                                videoTime += Second / 4;
                            }
                            Write(writer, audio, sound, chunk, audioTime, end - audioTime);
                            audioTime = end;
                        }
                        break;
                    default:
                        throw new InvalidDataException("Unknown recording packet " + packet);
                }
            }
        }

        private static void ReadFully(BinaryReader reader, byte[] data, int size)
        {
            int offset = 0;
            while (offset < size)
            {
                int count = reader.Read(data, offset, size - offset);
                if (count == 0) throw new EndOfStreamException();
                offset += count;
            }
        }

        private static void Write(IMFSinkWriter writer, int stream, byte[] data, int length, long time, long duration)
        {
            IMFMediaBuffer buffer = null;
            IMFSample sample = null;
            try
            {
                MFCreateMemoryBuffer(length, out buffer);
                buffer.Lock(out IntPtr memory, IntPtr.Zero, IntPtr.Zero);
                try { Marshal.Copy(data, 0, memory, length); }
                finally { buffer.Unlock(); }
                buffer.SetCurrentLength(length);
                MFCreateSample(out sample);
                sample.AddBuffer(buffer);
                sample.SetSampleTime(time);
                sample.SetSampleDuration(duration);
                writer.WriteSample(stream, sample);
            }
            finally
            {
                if (sample != null) Marshal.ReleaseComObject(sample);
                if (buffer != null) Marshal.ReleaseComObject(buffer);
            }
        }

        private static void Thumbnail(string file, byte[] pixels, int width, int height)
        {
            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                using (var frame = new Bitmap(width, height, width * 4, PixelFormat.Format32bppRgb, handle.AddrOfPinnedObject()))
                using (var small = new Bitmap(320, (320 * height + width / 2) / width))
                {
                    using (var g = Graphics.FromImage(small))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(frame, 0, 0, small.Width, small.Height);
                    }
                    small.Save(file, ImageFormat.Jpeg);
                }
            }
            finally { handle.Free(); }
        }
    }
}
