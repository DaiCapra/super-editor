using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace SuperEditor;

/// <summary>
/// What <see cref="WindowFrame"/> and <see cref="Play.GameHost"/> need of Windows: its messages, its numbers and the calls themselves. A bool goes over
/// as Windows' own BOOL and a struct with its fields in order, which is what .NET does unless it's told otherwise.
/// </summary>
internal static class WindowsApi
{
    public const uint WmNull = 0x0000;
    public const uint WmClose = 0x0010;
    public const uint WmNcCalcSize = 0x0083;
    public const uint WmNcHitTest = 0x0084;
    public const uint WmNcPaint = 0x0085;
    public const uint WmNcActivate = 0x0086;
    public const uint WmNcMouseMove = 0x00A0;
    public const uint WmNcLeftDown = 0x00A1;
    public const uint WmNcLeftUp = 0x00A2;
    public const uint WmNcLeftDoubleClick = 0x00A3;
    public const uint WmNcRightDown = 0x00A4;
    public const uint WmNcRightUp = 0x00A5;
    public const uint WmSysCommand = 0x0112;
    public const uint WmMouseMove = 0x0200;
    public const uint WmLeftDown = 0x0201;
    public const uint WmLeftUp = 0x0202;
    public const uint WmRightDown = 0x0204;
    public const uint WmMiddleDown = 0x0207;
    public const uint WmSideDown = 0x020B;
    public const uint WmCaptureChanged = 0x0215;
    public const uint WmNcMouseLeave = 0x02A2;
    public const uint WmMouseLeave = 0x02A3;

    public const nint HitClient = 1;
    public const nint HitCaption = 2;
    public const nint HitMaximize = 9;
    public const nint HitLeft = 10;
    public const nint HitRight = 11;
    public const nint HitTop = 12;
    public const nint HitTopLeft = 13;
    public const nint HitTopRight = 14;
    public const nint HitBottom = 15;
    public const nint HitBottomLeft = 16;
    public const nint HitBottomRight = 17;

    public const int GwlStyle = -16;
    public const int GwlWindowProcedure = -4;
    public const uint WsPopup = 0x80000000;
    public const uint WsChild = 0x40000000;
    public const uint WsVisible = 0x10000000;
    public const uint WsClipSiblings = 0x04000000;
    public const uint WsClipChildren = 0x02000000;
    public const uint WsOverlappedWindow = 0x00CF0000;

    public const uint SwpNoZOrder = 0x0004;
    public const uint SwpNoActivate = 0x0010;
    public const uint SwpFrameChanged = 0x0020;

    /// <summary>Leaves the change to the window's own thread, so a program that's busy keeps no one waiting.</summary>
    public const uint SwpAsync = 0x4000;

    public const int SwHide = 0;
    public const int SwMaximize = 3;
    public const int SwMinimize = 6;
    public const int SwShowInactive = 8;
    public const int SwRestore = 9;

    public const uint MonitorDefaultToNull = 0;
    public const uint MonitorDefaultToNearest = 2;

    /// <summary>The first window inside another.</summary>
    public const uint GwChild = 5;

    public const uint ScSize = 0xF000;
    public const uint ScMove = 0xF010;
    public const uint ScMinimize = 0xF020;
    public const uint ScMaximize = 0xF030;
    public const uint ScRestore = 0xF120;
    public const uint MfGrayed = 0x0001;
    public const uint TpmRightButton = 0x0002;
    public const uint TpmReturnCommand = 0x0100;

    public const uint WmSetIcon = 0x0080;
    public const nint IconSmall = 0;
    public const nint IconBig = 1;
    public const uint ImageIcon = 1;
    public const uint LrShared = 0x8000;
    public const int SmIconWidth = 11;
    public const int SmIconHeight = 12;
    public const int SmSmallIconWidth = 49;
    public const int SmSmallIconHeight = 50;

    /// <summary>The number .NET gives the icon it builds into a program, which is the one named in the project file.</summary>
    public const nint ProgramIcon = 32512;

    public const uint CfUnicodeText = 13;

    public const uint TmeLeave = 0x0002;
    public const uint TmeNonClient = 0x0010;

    // Both halves are signed: a monitor left of or above the main one has negative coordinates.
    public static Point Unpack(nint packed) => new((short)(packed & 0xFFFF), (short)((packed >> 16) & 0xFFFF));

    public static nint Pack(Point point) => (nint)(((point.Y & 0xFFFF) << 16) | (point.X & 0xFFFF));

    public delegate nint WindowProcedure(nint window, uint message, nint wParam, nint lParam);

    public delegate void MessageAnswer(nint window, uint message, nint state, nint result);

    public delegate bool WindowVisitor(nint window, nint state);

    /// <summary>A screen, as Windows tells of it. Its fields are those of MONITORINFO.</summary>
    public struct MonitorDetails
    {
        public int Size;
        public WindowBounds Monitor;
        public WindowBounds Work;
        public uint Flags;
    }

    /// <summary>A kind of window, as Windows is told of it. Its fields are those of WNDCLASSEXW.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WindowKind
    {
        public int Size;
        public uint Style;
        public nint Procedure;
        public int KindBytes;
        public int WindowBytes;
        public nint Module;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public string? Menu;
        public string Name;
        public nint SmallIcon;
    }

    public struct TrackMouse
    {
        public int Size;
        public uint Flags;
        public nint Window;
        public uint HoverTime;
    }

    /// <summary>A message as a thread takes it in.</summary>
    public struct ThreadMessage
    {
        public nint Window;
        public uint Kind;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public Point At;
        public uint Private;
    }

    [DllImport("user32.dll")]
    public static extern int GetMessageW(out ThreadMessage message, nint window, uint first, uint last);

    [DllImport("user32.dll")]
    public static extern nint DispatchMessageW(ref ThreadMessage message);

    [DllImport("user32.dll")]
    public static extern nint SetParent(nint window, nint parent);

    /// <summary>Stops every thread of a program. It isn't in Windows' documentation, but has been there unchanged since Windows XP.</summary>
    [DllImport("ntdll.dll")]
    public static extern int NtSuspendProcess(nint process);

    [DllImport("ntdll.dll")]
    public static extern int NtResumeProcess(nint process);

    [DllImport("user32.dll")]
    public static extern nint GetWindowLongPtrW(nint window, int index);

    [DllImport("user32.dll")]
    public static extern nint SetWindowLongPtrW(nint window, int index, nint value);

    [DllImport("user32.dll")]
    public static extern nint CallWindowProcW(nint previous, nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(nint window, out WindowBounds bounds);

    [DllImport("user32.dll")]
    public static extern bool GetClientRect(nint window, out WindowBounds inside);

    [DllImport("user32.dll")]
    public static extern bool AdjustWindowRectExForDpi(ref WindowBounds bounds, uint style, bool menu, uint extendedStyle, uint dpi);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll")]
    public static extern nint DefWindowProcW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    public static extern nint SetCapture(nint window);

    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    public static extern bool ClientToScreen(nint window, ref Point point);

    [DllImport("user32.dll")]
    public static extern bool ScreenToClient(nint window, ref Point point);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    public static extern nint WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    public static extern bool IsZoomed(nint window);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(nint window);

    /// <summary>The screen a rectangle is on, or zero when it's on none and the flags ask for that.</summary>
    [DllImport("user32.dll")]
    public static extern nint MonitorFromRect(ref WindowBounds bounds, uint flags);

    [DllImport("user32.dll")]
    public static extern bool GetMonitorInfoW(nint monitor, ref MonitorDetails details);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    public static extern nint GetSystemMenu(nint window, bool revert);

    [DllImport("user32.dll")]
    public static extern int EnableMenuItem(nint menu, uint item, uint state);

    [DllImport("user32.dll")]
    public static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window, nint area);

    [DllImport("user32.dll")]
    public static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    public static extern bool TrackMouseEvent(ref TrackMouse track);

    [DllImport("user32.dll")]
    public static extern bool EnumThreadWindows(uint thread, WindowVisitor visitor, nint state);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassNameW(nint window, StringBuilder name, int capacity);

    [DllImport("user32.dll")]
    public static extern nint SendMessageW(nint window, uint message, nint wParam, nint lParam);

    /// <summary>Sends a message without waiting: the answer comes once the window's thread has handled it.</summary>
    [DllImport("user32.dll")]
    public static extern bool SendMessageCallbackW(nint window, uint message, nint wParam, nint lParam, MessageAnswer answer, nint state);

    [DllImport("user32.dll")]
    public static extern nint LoadImageW(nint module, nint name, uint kind, int width, int height, uint flags);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern ushort RegisterClassExW(ref WindowKind kind);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint CreateWindowExW(
        uint extendedStyle, string kind, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint state);

    [DllImport("user32.dll")]
    public static extern nint GetActiveWindow();

    [DllImport("user32.dll")]
    public static extern bool OpenClipboard(nint window);

    [DllImport("user32.dll")]
    public static extern bool EmptyClipboard();

    [DllImport("user32.dll")]
    public static extern nint SetClipboardData(uint format, nint memory);

    [DllImport("user32.dll")]
    public static extern bool CloseClipboard();

    [DllImport("user32.dll")]
    public static extern bool IsWindow(nint window);

    [DllImport("user32.dll")]
    public static extern nint GetWindow(nint window, uint which);

    [DllImport("user32.dll")]
    public static extern nint GetFocus();

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKeyW(uint code, uint kind);

    [DllImport("user32.dll")]
    public static extern nint SetFocus(nint window);

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(nint window, out uint process);

    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint thread, uint to, bool attach);

    [DllImport("user32.dll")]
    public static extern nint GetPropW(nint window, nint name);

    [DllImport("user32.dll")]
    public static extern int SetPropW(nint window, nint name, nint value);

    [DllImport("user32.dll")]
    public static extern nint RemovePropW(nint window, nint name);

    [DllImport("kernel32.dll")]
    public static extern bool VirtualProtect(nint place, nint size, uint access, out uint before);

    [DllImport("gdi32.dll")]
    public static extern nint CreateSolidBrush(uint color);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern nint GetModuleHandleW(string? name);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();
}
