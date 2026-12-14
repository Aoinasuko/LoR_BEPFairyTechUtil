using System;
using System.Runtime.InteropServices;

namespace BEPFTU.Record
{
    // Subset of mfapi.h, mfobjects.h and mfreadwrite.h. Native HRESULTs are
    // translated to exceptions. The Skip slots keep the SDK's COM method order.
    internal static class MediaFoundation
    {
        [DllImport("mfplat.dll", PreserveSig = false)]
        internal static extern void MFStartup(int version, int flags);

        [DllImport("mfplat.dll", PreserveSig = false)]
        internal static extern void MFShutdown();

        [DllImport("mfplat.dll", PreserveSig = false)]
        internal static extern void MFCreateMediaType(out IMFMediaType type);

        [DllImport("mfplat.dll", PreserveSig = false)]
        internal static extern void MFCreateSample(out IMFSample sample);

        [DllImport("mfplat.dll", PreserveSig = false)]
        internal static extern void MFCreateMemoryBuffer(int size, out IMFMediaBuffer buffer);

        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
        internal static extern void MFCreateSinkWriterFromURL(string file, IntPtr stream, IntPtr attributes, out IMFSinkWriter writer);

        internal static readonly Guid MajorType = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        internal static readonly Guid Subtype = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        internal static readonly Guid Video = new Guid("73646976-0000-0010-8000-00aa00389b71");
        internal static readonly Guid Rgb32 = new Guid("00000016-0000-0010-8000-00aa00389b71");
        internal static readonly Guid H264 = new Guid("34363248-0000-0010-8000-00aa00389b71");
        internal static readonly Guid FrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
        internal static readonly Guid FrameRate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
        internal static readonly Guid PixelAspectRatio = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
        internal static readonly Guid InterlaceMode = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
        internal static readonly Guid DefaultStride = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        internal static readonly Guid AvgBitrate = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
        internal static readonly Guid Audio = new Guid("73647561-0000-0010-8000-00aa00389b71");
        internal static readonly Guid Aac = new Guid("00001610-0000-0010-8000-00aa00389b71");
        internal static readonly Guid Pcm = new Guid("00000001-0000-0010-8000-00aa00389b71");
        internal static readonly Guid Channels = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a");
        internal static readonly Guid SampleRate = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
        internal static readonly Guid BitsPerSample = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
        internal static readonly Guid BlockAlignment = new Guid("322de230-9eeb-43bd-ab7a-ff412251541d");
        internal static readonly Guid AvgBytesPerSecond = new Guid("1aab75c8-cfef-451c-ab95-ac034b8e1731");
    }

    [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMFSinkWriter
    {
        void AddStream(IMFMediaType type, out int stream);
        void SetInputMediaType(int stream, IMFMediaType type, IntPtr encodingParameters);
        void BeginWriting();
        void WriteSample(int stream, IMFSample sample);
        void SkipSendStreamTick();
        void SkipPlaceMarker();
        void SkipNotifyEndOfSegment();
        void SkipFlush();
        void FinalizeFile();
    }

    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMFMediaType
    {
        // IMFAttributes
        void Skip01(); void Skip02(); void Skip03(); void Skip04(); void Skip05(); void Skip06();
        void Skip07(); void Skip08(); void Skip09(); void Skip10(); void Skip11(); void Skip12();
        void Skip13(); void Skip14(); void Skip15(); void Skip16(); void Skip17(); void Skip18();
        void SetUINT32(in Guid key, int value);
        void SetUINT64(in Guid key, long value);
        void SkipSetDouble();
        void SetGUID(in Guid key, in Guid value);
    }

    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMFSample
    {
        // IMFAttributes
        void Skip01(); void Skip02(); void Skip03(); void Skip04(); void Skip05(); void Skip06();
        void Skip07(); void Skip08(); void Skip09(); void Skip10(); void Skip11(); void Skip12();
        void Skip13(); void Skip14(); void Skip15(); void Skip16(); void Skip17(); void Skip18();
        void Skip19(); void Skip20(); void Skip21(); void Skip22(); void Skip23(); void Skip24();
        void Skip25(); void Skip26(); void Skip27(); void Skip28(); void Skip29(); void Skip30();
        void SkipGetFlags();
        void SkipSetFlags();
        void SkipGetTime();
        void SetSampleTime(long time);
        void SkipGetDuration();
        void SetSampleDuration(long duration);
        void SkipGetBufferCount();
        void SkipGetBufferByIndex();
        void SkipConvertToContiguousBuffer();
        void AddBuffer(IMFMediaBuffer buffer);
    }

    [ComImport, Guid("045fa593-8799-42b8-bc8d-8968c6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMFMediaBuffer
    {
        void Lock(out IntPtr memory, IntPtr maximum, IntPtr length);
        void Unlock();
        void SkipGetCurrentLength();
        void SetCurrentLength(int length);
    }
}
