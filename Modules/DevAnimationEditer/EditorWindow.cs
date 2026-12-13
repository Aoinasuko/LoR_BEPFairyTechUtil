using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;

namespace BEPFTU.DevAnimationEditer
{
    internal struct EditorInput
    {
        internal int Message, X, Y, Key;
        internal bool Shift;
    }

    // The editor owns a separate message queue. Neither sizing the HWND nor a
    // slow paint can block the game's message loop. Only pixels and input cross
    // the thread boundary.
    internal sealed class EditorWindow : IDisposable
    {
        private const string Title = "BEPFTU.DevAnimationEditer";
        private const int WindowStyle = 0x00cf0000; // WS_OVERLAPPEDWINDOW
        private const int ActivateMessage = 0x8001;
        private const int Close = 0x10, MouseMove = 0x200, LeftDown = 0x201, LeftUp = 0x202;
        private readonly object sync = new object();
        private readonly Queue<EditorInput> input = new Queue<EditorInput>();
        private EditorInput? lastMove;
        private readonly int width, height;
        private readonly IntPtr game;
        private byte[] front, back;
        private bool frameReady, dragging, tracking;
        private Exception startupError;
        private volatile bool closed;
        private volatile IntPtr handle;

        // Keep the reverse P/Invoke delegate rooted until the class is unregistered.
        private static readonly WindowProc Callback = Dispatch;
        [ThreadStatic] private static EditorWindow owner;

        internal bool Closed => closed;
        internal IntPtr Handle => handle;

        internal EditorWindow(int width, int height)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
                throw new PlatformNotSupportedException("The animation editor window requires Windows.");
            if (width < 1 || height < 1) throw new ArgumentOutOfRangeException();
            this.width = width;
            this.height = height;
            game = GetActiveWindow();
            front = new byte[checked(width * height * 4)];
            back = new byte[front.Length];
            var thread = new Thread(Run) { IsBackground = true, Name = Title };
            lock (sync)
            {
                thread.Start();
                // Signal before showing the window, since activating it can send
                // synchronous focus notifications to the Unity thread.
                if (!Monitor.Wait(sync, 3000))
                {
                    closed = true;
                    throw new TimeoutException("Could not start the animation editor window.");
                }
                if (handle == IntPtr.Zero)
                    throw new InvalidOperationException("Could not create the animation editor window.", startupError);
            }
        }

        internal void Activate()
        {
            var h = handle;
            if (!closed && h != IntPtr.Zero) PostMessageW(h, ActivateMessage, IntPtr.Zero, IntPtr.Zero);
        }

        internal void Present(IntPtr bottomUpBgra)
        {
            var h = handle;
            if (closed || h == IntPtr.Zero || bottomUpBgra == IntPtr.Zero) return;
            lock (sync)
            {
                Marshal.Copy(bottomUpBgra, back, 0, back.Length);
                if (frameReady) return;
                frameReady = true;
            }
            InvalidateRect(h, IntPtr.Zero, false);
        }

        internal bool TryRead(out EditorInput e)
        {
            lock (sync)
            {
                if (input.Count > 0) { e = input.Dequeue(); return true; }
                e = lastMove.GetValueOrDefault();
                if (!lastMove.HasValue) return false;
                lastMove = null;
                return true;
            }
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            var h = handle;
            // Never join the window thread while Windows may be transferring focus.
            if (h != IntPtr.Zero) PostMessageW(h, Close, IntPtr.Zero, IntPtr.Zero);
        }

        private void Run()
        {
            owner = this;
            var name = Title + "." + Guid.NewGuid().ToString("N");
            var wc = new WindowClass();
            bool registered = false;
            try
            {
                wc.Instance = GetModuleHandleW(null);
                wc.Name = name;
                wc.Cursor = LoadCursorW(IntPtr.Zero, (IntPtr)32512);
                wc.Procedure = Marshal.GetFunctionPointerForDelegate(Callback);
                if (RegisterClassW(ref wc) == 0) throw new Win32Exception();
                registered = true;
                var bounds = InitialBounds();
                var h = CreateWindowExW(0, name, Title, WindowStyle, bounds.Left, bounds.Top,
                    bounds.Width, bounds.Height, IntPtr.Zero, IntPtr.Zero, wc.Instance, IntPtr.Zero);
                if (h == IntPtr.Zero) throw new Win32Exception();
                lock (sync)
                {
                    handle = h;
                    Monitor.Pulse(sync);
                }
                if (closed) return;
                ShowWindow(h, 5); // SW_SHOW
                SetForegroundWindow(h);
                while (!closed && GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
                {
                    TranslateMessage(ref msg);
                    DispatchMessageW(ref msg);
                }
            }
            catch (Exception ex) { startupError = ex; }
            finally
            {
                closed = true;
                if (handle != IntPtr.Zero) DestroyWindow(handle);
                handle = IntPtr.Zero;
                if (registered) UnregisterClassW(name, wc.Instance);
                owner = null;
                lock (sync) Monitor.Pulse(sync);
            }
        }

        private Rect InitialBounds()
        {
            var monitor = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (!GetMonitorInfoW(MonitorFromWindow(game, 2), ref monitor)) throw new Win32Exception();
            var area = monitor.Work;
            var frame = new Rect();
            if (!AdjustWindowRect(ref frame, WindowStyle, false)) throw new Win32Exception();
            const int gap = 10;
            double scale = Math.Min(Math.Min(830, area.Width - frame.Width - gap * 2) / (double)width,
                Math.Min(850, area.Height - frame.Height - gap * 2) / (double)height);
            int w = Math.Max(1, (int)(width * scale)) + frame.Width;
            int h = Math.Max(1, (int)(height * scale)) + frame.Height;
            int x = area.Right - gap - w;
            if (game != IntPtr.Zero && GetWindowRect(game, out var rect))
                x = Math.Max(area.Left + gap, Math.Min(x, rect.Right + gap));
            int y = area.Top + (area.Height - h) / 2;
            return new Rect { Left = x, Top = y, Right = x + w, Bottom = y + h };
        }

        private static IntPtr Dispatch(IntPtr h, int message, IntPtr w, IntPtr l)
        {
            try
            {
                if (owner != null) return owner.Process(h, message, w, l);
            }
            catch (Exception ex)
            {
                // An exception may never unwind through user32's callback.
                if (owner != null) { owner.startupError = ex; owner.closed = true; }
            }
            return DefWindowProcW(h, message, w, l);
        }

        private IntPtr Process(IntPtr h, int message, IntPtr w, IntPtr l)
        {
            switch (message)
            {
                case 0x02: // WM_DESTROY. No WM_QUIT is needed, even on this thread.
                    handle = IntPtr.Zero;
                    closed = true;
                    return IntPtr.Zero;
                case ActivateMessage:
                    if (IsIconic(h)) ShowWindow(h, 9); // SW_RESTORE
                    SetForegroundWindow(h);
                    return IntPtr.Zero;
                case 0x05: // WM_SIZE
                    InvalidateRect(h, IntPtr.Zero, false);
                    return IntPtr.Zero;
                case 0x14: return (IntPtr)1; // WM_ERASEBKGND
                case 0x0f: Paint(h); return IntPtr.Zero;
                case 0x08: // WM_KILLFOCUS
                case 0x1f: // WM_CANCELMODE
                case 0x215: // WM_CAPTURECHANGED
                    if (dragging)
                    {
                        dragging = false;
                        if (GetCapture() == h) ReleaseCapture();
                        Send(LeftUp, -1, -1);
                    }
                    if (message == 0x08) Send(message, -1, -1);
                    break;
                case 0x100: // WM_KEYDOWN
                case 0x101: // WM_KEYUP
                case 0x102: // WM_CHAR, including UTF-16 input from the IME
                    Send(message, 0, 0, (int)w);
                    return IntPtr.Zero;
                case 0x2a3: // WM_MOUSELEAVE
                    tracking = false;
                    if (!dragging) Send(MouseMove, -1, -1);
                    return IntPtr.Zero;
                case MouseMove:
                case LeftDown:
                case LeftUp:
                case 0x204: // WM_RBUTTONDOWN
                case 0x205: // WM_RBUTTONUP
                case 0x20a: // WM_MOUSEWHEEL
                    Mouse(h, message, w, l);
                    return IntPtr.Zero;
            }
            return DefWindowProcW(h, message, w, l);
        }

        private void Mouse(IntPtr h, int message, IntPtr w, IntPtr l)
        {
            if (message == LeftDown) { dragging = true; SetCapture(h); }
            if (message == LeftUp)
            {
                dragging = false;
                if (GetCapture() == h) ReleaseCapture();
            }
            if (message == MouseMove && !tracking)
            {
                var request = new Track { Size = Marshal.SizeOf(typeof(Track)), Flags = 2, Window = h };
                tracking = TrackMouseEvent(ref request);
            }
            var p = new Point { X = (short)(long)l, Y = (short)((long)l >> 16) };
            int delta = 0;
            if (message == 0x20a)
            {
                ScreenToClient(h, ref p);
                delta = (short)((long)w >> 16);
            }
            GetClientRect(h, out var client);
            var r = Viewport(client);
            Send(message, (int)Math.Floor((p.X - r.Left) * (double)width / r.Width),
                (int)Math.Floor((p.Y - r.Top) * (double)height / r.Height), delta);
        }

        private void Send(int message, int x, int y, int key = 0)
        {
            var e = new EditorInput { Message = message, X = x, Y = y, Key = key, Shift = GetKeyState(0x10) < 0 };
            lock (sync)
            {
                if (message == MouseMove) { lastMove = e; return; }
                if (lastMove.HasValue) { input.Enqueue(lastMove.Value); lastMove = null; }
                input.Enqueue(e);
                while (input.Count > 1024) input.Dequeue();
            }
        }

        private Rect Viewport(Rect client)
        {
            double scale = Math.Min(client.Width / (double)width, client.Height / (double)height);
            int w = Math.Max(1, (int)Math.Round(width * scale)), h = Math.Max(1, (int)Math.Round(height * scale));
            int left = (client.Width - w) / 2, top = (client.Height - h) / 2;
            return new Rect { Left = left, Top = top, Right = left + w, Bottom = top + h };
        }

        private void Paint(IntPtr h)
        {
            var dc = BeginPaint(h, out var paint);
            try
            {
                if (dc == IntPtr.Zero || !GetClientRect(h, out var client) || client.Width <= 0 || client.Height <= 0) return;
                lock (sync)
                {
                    if (frameReady)
                    {
                        var previous = front;
                        front = back;
                        back = previous;
                        frameReady = false;
                    }
                }
                var r = Viewport(client);
                const int Black = 0x42; // BLACKNESS
                if (r.Width < client.Width)
                {
                    PatBlt(dc, 0, 0, r.Left, client.Height, Black);
                    PatBlt(dc, r.Right, 0, client.Width - r.Right, client.Height, Black);
                }
                if (r.Height < client.Height)
                {
                    PatBlt(dc, 0, 0, client.Width, r.Top, Black);
                    PatBlt(dc, 0, r.Bottom, client.Width, client.Height - r.Bottom, Black);
                }
                var bitmap = new BitmapHeader { Size = 40, Width = width, Height = height, Planes = 1, Bits = 32 };
                SetStretchBltMode(dc, 4); // HALFTONE
                SetBrushOrgEx(dc, 0, 0, IntPtr.Zero);
                StretchDIBits(dc, r.Left, r.Top, r.Width, r.Height, 0, 0, width, height, front, ref bitmap, 0, 0xcc0020);
            }
            finally { EndPaint(h, ref paint); }
        }

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate IntPtr WindowProc(IntPtr h, int message, IntPtr w, IntPtr l);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WindowClass
        {
            internal int Style;
            internal IntPtr Procedure;
            internal int ClassExtra, WindowExtra;
            internal IntPtr Instance, Icon, Cursor, Background, Menu;
            internal string Name;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            internal int Left, Top, Right, Bottom;
            internal int Width => Right - Left;
            internal int Height => Bottom - Top;
        }

        [StructLayout(LayoutKind.Sequential)] private struct Point { internal int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { internal int Size; internal Rect Screen, Work; internal int Flags; }
        [StructLayout(LayoutKind.Sequential)] private struct Track { internal int Size, Flags; internal IntPtr Window; internal int Hover; }
        [StructLayout(LayoutKind.Sequential)] private struct Message
        {
            internal IntPtr Window;
            internal int Id;
            internal IntPtr W, L;
            internal int Time;
            internal Point Position;
            internal int Reserved;
        }
        [StructLayout(LayoutKind.Sequential)] private struct PaintInfo
        {
            internal IntPtr DC;
            internal int Erase;
            internal Rect Area;
            internal int Restore, Increment, Reserved0, Reserved1, Reserved2, Reserved3, Reserved4, Reserved5, Reserved6, Reserved7;
        }
        [StructLayout(LayoutKind.Sequential)] private struct BitmapHeader
        {
            internal int Size, Width, Height;
            internal ushort Planes, Bits;
            internal int Compression, ImageSize, XPels, YPels, Used, Important;
        }

        private const string User = "user32.dll", Gdi = "gdi32.dll";
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern IntPtr GetModuleHandleW(string module);
        [DllImport(User, SetLastError = true)] private static extern ushort RegisterClassW(ref WindowClass wc);
        [DllImport(User, CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern bool UnregisterClassW(string name, IntPtr instance);
        [DllImport(User, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(int ex, string name, string title, int style, int x, int y, int width, int height,
            IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport(User)] private static extern IntPtr GetActiveWindow();
        [DllImport(User)] private static extern IntPtr MonitorFromWindow(IntPtr h, int flags);
        [DllImport(User, SetLastError = true)] private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
        [DllImport(User, SetLastError = true)] private static extern bool AdjustWindowRect(ref Rect r, int style, bool menu);
        [DllImport(User)] private static extern bool GetWindowRect(IntPtr h, out Rect r);
        [DllImport(User)] private static extern bool GetClientRect(IntPtr h, out Rect r);
        [DllImport(User)] private static extern IntPtr LoadCursorW(IntPtr instance, IntPtr id);
        [DllImport(User)] private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport(User)] private static extern bool IsIconic(IntPtr h);
        [DllImport(User)] private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport(User)] private static extern bool DestroyWindow(IntPtr h);
        [DllImport(User)] private static extern int GetMessageW(out Message m, IntPtr h, int min, int max);
        [DllImport(User)] private static extern bool TranslateMessage(ref Message m);
        [DllImport(User)] private static extern IntPtr DispatchMessageW(ref Message m);
        [DllImport(User)] private static extern IntPtr DefWindowProcW(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport(User)] private static extern bool PostMessageW(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport(User)] private static extern short GetKeyState(int key);
        [DllImport(User)] private static extern IntPtr SetCapture(IntPtr h);
        [DllImport(User)] private static extern IntPtr GetCapture();
        [DllImport(User)] private static extern bool ReleaseCapture();
        [DllImport(User)] private static extern bool ScreenToClient(IntPtr h, ref Point p);
        [DllImport(User)] private static extern bool TrackMouseEvent(ref Track request);
        [DllImport(User)] private static extern bool InvalidateRect(IntPtr h, IntPtr rect, bool erase);
        [DllImport(User)] private static extern IntPtr BeginPaint(IntPtr h, out PaintInfo info);
        [DllImport(User)] private static extern bool EndPaint(IntPtr h, ref PaintInfo info);
        [DllImport(Gdi)] private static extern bool PatBlt(IntPtr dc, int x, int y, int width, int height, int rop);
        [DllImport(Gdi)] private static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport(Gdi)] private static extern bool SetBrushOrgEx(IntPtr dc, int x, int y, IntPtr previous);
        [DllImport(Gdi)] private static extern int StretchDIBits(IntPtr dc, int x, int y, int width, int height,
            int srcX, int srcY, int srcWidth, int srcHeight, [In] byte[] pixels, ref BitmapHeader header, int usage, int rop);
    }
}
