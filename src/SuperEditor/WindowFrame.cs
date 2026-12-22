using System.Runtime.InteropServices;
using System.Text;

namespace SuperEditor;

/// <summary>The edges of a window that a drag moves. A corner is two of them.</summary>
[Flags]
public enum WindowEdges
{
    None = 0,
    Left = 1,
    Top = 2,
    Right = 4,
    Bottom = 8,
}

/// <summary>Where a window is on the screen, in pixels.</summary>
public readonly record struct WindowBounds(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;
}

/// <summary>
/// Takes the system's title bar off the editor's window on Windows and lets <see cref="TitleBar"/> stand in for it. The
/// window keeps a normal window's style, so it still has its shadow, resizes from its edges, snaps and animates. Super
/// has no option for this, so it's done by answering the window's messages before Super does. Until
/// <see cref="Attach"/> has found a window, as in a test or a screenshot, it does nothing.
/// <para>
/// A drag on an edge, or on the grip in <see cref="StatusBar"/>, is followed here and not by Windows. Windows resizes
/// a window inside a loop of its own that the game doesn't get out of until the button is let go, so nothing was
/// drawn while the window changed size and the title bar's buttons stayed where they had been.
/// </para>
/// </summary>
public sealed class WindowFrame
{
    /// <summary>The smallest the window's inside gets, in interface units: room for the title bar's parts and a little scene.</summary>
    public const float SmallestWidth = 640f;
    public const float SmallestHeight = 400f;

    private const uint WmNcCalcSize = 0x0083;
    private const uint WmNcHitTest = 0x0084;
    private const uint WmNcPaint = 0x0085;
    private const uint WmNcActivate = 0x0086;
    private const uint WmNcMouseMove = 0x00A0;
    private const uint WmNcLeftDown = 0x00A1;
    private const uint WmNcLeftUp = 0x00A2;
    private const uint WmNcLeftDoubleClick = 0x00A3;
    private const uint WmNcRightDown = 0x00A4;
    private const uint WmNcRightUp = 0x00A5;
    private const uint WmSysCommand = 0x0112;
    private const uint WmMouseMove = 0x0200;
    private const uint WmLeftDown = 0x0201;
    private const uint WmLeftUp = 0x0202;
    private const uint WmCaptureChanged = 0x0215;
    private const uint WmNcMouseLeave = 0x02A2;
    private const uint WmMouseLeave = 0x02A3;

    private const nint HitClient = 1;
    private const nint HitCaption = 2;
    private const nint HitMaximize = 9;
    private const nint HitLeft = 10;
    private const nint HitRight = 11;
    private const nint HitTop = 12;
    private const nint HitTopLeft = 13;
    private const nint HitTopRight = 14;
    private const nint HitBottom = 15;
    private const nint HitBottomLeft = 16;
    private const nint HitBottomRight = 17;

    private const int GwlStyle = -16;
    private const int GwlWindowProcedure = -4;
    private const uint WsPopup = 0x80000000;
    private const uint WsOverlappedWindow = 0x00CF0000;

    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;

    private const int SwMaximize = 3;
    private const int SwMinimize = 6;
    private const int SwRestore = 9;

    private const uint ScSize = 0xF000;
    private const uint ScMove = 0xF010;
    private const uint ScMinimize = 0xF020;
    private const uint ScMaximize = 0xF030;
    private const uint ScRestore = 0xF120;
    private const uint MfGrayed = 0x0001;
    private const uint TpmRightButton = 0x0002;
    private const uint TpmReturnCommand = 0x0100;

    private const uint TmeLeave = 0x0002;
    private const uint TmeNonClient = 0x0010;

    /// <summary>
    /// How far down from the top edge still resizes the window, and how far in from a side the top edge is a corner,
    /// in pixels on a screen that isn't scaled. The other edges have the system's own grips, outside the picture.
    /// </summary>
    private const int TopGrip = 5;
    private const int TopCorner = 14;
    private const float UnscaledDpi = 96f;

    private readonly Func<float> _scale;

    // Windows only holds a pointer to it, so it's kept here for as long as the window is open.
    private readonly WindowProcedure _procedure;
    private nint _previous;
    private nint _window;
    private bool _overMaximize;

    // The edges being dragged, where the mouse was when it took them, and where the window was then.
    private WindowEdges _dragged;
    private Point _draggedFrom;
    private WindowBounds _draggedBounds;

    /// <param name="scale">How many pixels one unit of the interface covers.</param>
    public WindowFrame(Func<float> scale)
    {
        _scale = scale;
        _procedure = Procedure;
    }

    /// <summary>Whether the editor draws its own title bar here. Elsewhere the window keeps the system's.</summary>
    public static bool IsSupported => OperatingSystem.IsWindows();

    public bool Maximized => _window != 0 && IsZoomed(_window);

    /// <summary>The edges a drag moves when Windows says this is under the mouse, or none for a part that resizes nothing.</summary>
    public static WindowEdges EdgesOf(nint hit) => hit switch
    {
        HitLeft => WindowEdges.Left,
        HitRight => WindowEdges.Right,
        HitTop => WindowEdges.Top,
        HitTopLeft => WindowEdges.Top | WindowEdges.Left,
        HitTopRight => WindowEdges.Top | WindowEdges.Right,
        HitBottom => WindowEdges.Bottom,
        HitBottomLeft => WindowEdges.Bottom | WindowEdges.Left,
        HitBottomRight => WindowEdges.Bottom | WindowEdges.Right,
        _ => WindowEdges.None,
    };

    /// <summary>
    /// Where a window is after some of its edges have followed the mouse this far, in pixels. It never gets smaller
    /// than the smallest size, and the edges that aren't dragged stay where they were.
    /// </summary>
    public static WindowBounds Resized(WindowBounds from, WindowEdges edges, int right, int down, int smallestWidth, int smallestHeight)
    {
        int left = from.Left;
        int top = from.Top;
        int farRight = from.Right;
        int bottom = from.Bottom;
        if (edges.HasFlag(WindowEdges.Left))
        {
            left = Math.Min(left + right, farRight - smallestWidth);
        }
        else if (edges.HasFlag(WindowEdges.Right))
        {
            farRight = Math.Max(farRight + right, left + smallestWidth);
        }

        if (edges.HasFlag(WindowEdges.Top))
        {
            top = Math.Min(top + down, bottom - smallestHeight);
        }
        else if (edges.HasFlag(WindowEdges.Bottom))
        {
            bottom = Math.Max(bottom + down, top + smallestHeight);
        }

        return new WindowBounds(left, top, farRight, bottom);
    }

    /// <summary>
    /// Finds the window and takes over its frame. The window must have opened borderless, so the system's title bar never
    /// shows, and this must run on its thread. A window inside another program's is left alone.
    /// </summary>
    public void Attach()
    {
        if (!IsSupported || _window != 0)
        {
            return;
        }

        nint window = FindWindow();
        if (window == 0)
        {
            return;
        }

        _window = window;
        _previous = SetWindowLongPtrW(window, GwlWindowProcedure, Marshal.GetFunctionPointerForDelegate(_procedure));

        // The grips go outside the picture, so the window grows by them and the picture keeps its size.
        uint style = ((uint)(GetWindowLongPtrW(window, GwlStyle) & 0xFFFFFFFF) & ~WsPopup) | WsOverlappedWindow;
        GetWindowRect(window, out var bounds);
        var outer = bounds;
        AdjustWindowRectExForDpi(ref outer, style, false, 0, GetDpiForWindow(window));
        SetWindowLongPtrW(window, GwlStyle, (nint)style);
        SetWindowPos(window, 0, outer.Left, bounds.Top, outer.Right - outer.Left, outer.Bottom - bounds.Top, SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
    }

    public void Minimize()
    {
        if (_window != 0)
        {
            ShowWindow(_window, SwMinimize);
        }
    }

    public void ToggleMaximized()
    {
        if (_window != 0)
        {
            ShowWindow(_window, Maximized ? SwRestore : SwMaximize);
        }
    }

    /// <summary>The window GLFW made on this thread, or zero. Only top-level windows are looked at.</summary>
    private static nint FindWindow()
    {
        nint found = 0;
        EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            var name = new StringBuilder(64);
            GetClassNameW(window, name, name.Capacity);
            if (name.ToString() != "GLFW30")
            {
                return true;
            }

            found = window;
            return false;
        }, 0);
        return found;
    }

    private nint Procedure(nint window, uint message, nint wParam, nint lParam)
    {
        switch (message)
        {
            case WmNcCalcSize when wParam != 0:
                return RemoveTitleBar(window, message, wParam, lParam);

            // The window opened without a border, and for such a window GLFW answers these two itself, so that no
            // title bar is drawn on it. This one has a frame again, though: the grips at its sides and bottom, which
            // Windows draws see-through. Left to GLFW they were never drawn, and showed as a black band round the picture.
            case WmNcPaint or WmNcActivate:
                return DefWindowProcW(window, message, wParam, lParam);

            case WmNcLeftDown when EdgesOf(wParam) != WindowEdges.None && !IsZoomed(window):
                StartDrag(EdgesOf(wParam), Unpack(lParam));
                return 0;
            case WmMouseMove when _dragged != WindowEdges.None:
                Drag(ToScreen(lParam));
                return 0;
            case WmLeftUp when _dragged != WindowEdges.None:
                Drag(ToScreen(lParam));
                _dragged = WindowEdges.None;
                ReleaseCapture();
                return 0;

            // Something else took the mouse, such as another window coming to the front.
            case WmCaptureChanged when _dragged != WindowEdges.None:
                _dragged = WindowEdges.None;
                break;

            case WmNcHitTest:
                nint hit = Forward(message, wParam, lParam);
                return hit == HitClient ? HitAt(lParam) : hit;

            // Windows 11 shows its snap layouts over a maximize button, which it knows by the answer to WM_NCHITTEST. It
            // then keeps the mouse from the window's inside, so the button's mouse is handed on to the interface here.
            case WmNcMouseMove when wParam == HitMaximize:
                _overMaximize = true;
                Forward(WmMouseMove, 0, ToClient(lParam));
                TrackLeaving();
                return 0;
            case WmNcMouseMove when _overMaximize:
            case WmNcMouseLeave when _overMaximize:
                _overMaximize = false;
                Forward(WmMouseLeave, 0, 0);
                break;
            case WmNcLeftDown or WmNcLeftDoubleClick when wParam == HitMaximize:
                Forward(WmLeftDown, 0, ToClient(lParam));
                return 0;
            case WmNcLeftUp when wParam == HitMaximize:
                Forward(WmLeftUp, 0, ToClient(lParam));
                return 0;

            case WmNcRightDown when wParam == HitCaption:
                return 0;
            case WmNcRightUp when wParam == HitCaption:
                ShowSystemMenu(Unpack(lParam));
                return 0;

            // The mouse left the inside only as far as Windows is concerned: it's on the maximize button.
            case WmMouseLeave when GetCursorPos(out var cursor) && WindowFromPoint(cursor) == window && HitAt(Pack(cursor)) == HitMaximize:
                return 0;
        }

        return Forward(message, wParam, lParam);
    }

    /// <summary>
    /// Gives the title bar's room to the picture and keeps the grips at the other edges. Windows makes a maximized window
    /// bigger than the screen by its grips, on every side, so there the picture starts that far down.
    /// </summary>
    private nint RemoveTitleBar(nint window, uint message, nint wParam, nint lParam)
    {
        // The parameters start with the window's bounds, which the answer replaces with those of its inside.
        var bounds = Marshal.PtrToStructure<Rect>(lParam);
        nint result = Forward(message, wParam, lParam);
        var inside = Marshal.PtrToStructure<Rect>(lParam);
        int grip = inside.Left - bounds.Left;
        inside.Top = IsZoomed(window) ? bounds.Top + grip : bounds.Top;
        Marshal.StructureToPtr(inside, lParam, false);
        return result;
    }

    /// <summary>What Windows should take a point inside the window for, given in screen coordinates.</summary>
    private nint HitAt(nint screenPoint)
    {
        var point = Unpack(screenPoint);
        ScreenToClient(_window, ref point);
        GetClientRect(_window, out var inside);
        bool resizes = !Maximized;
        float zoom = GetDpiForWindow(_window) / UnscaledDpi;
        if (resizes && point.Y < TopGrip * zoom)
        {
            float corner = TopCorner * zoom;
            return point.X < corner ? HitTopLeft : point.X >= inside.Right - corner ? HitTopRight : HitTop;
        }

        float scale = _scale();
        if (resizes && StatusBar.IsGrip(point.X / scale, point.Y / scale, inside.Right / scale, inside.Bottom / scale))
        {
            return HitBottomRight;
        }

        return TitleBar.PartAt(point.X / scale, point.Y / scale, inside.Right / scale) switch
        {
            TitleBarPart.Handle => HitCaption,
            TitleBarPart.Maximize => HitMaximize,
            _ => HitClient,
        };
    }

    /// <summary>Takes hold of some of the window's edges, which follow the mouse until its button is let go.</summary>
    private void StartDrag(WindowEdges edges, Point from)
    {
        GetWindowRect(_window, out var bounds);
        _dragged = edges;
        _draggedFrom = from;
        _draggedBounds = new WindowBounds(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);

        // The mouse is this window's until the button is let go, wherever it goes.
        SetCapture(_window);
    }

    private void Drag(Point to)
    {
        // The smallest size is the inside's, and the window is bigger than its inside by the grips round it.
        GetWindowRect(_window, out var outside);
        GetClientRect(_window, out var inside);
        float scale = _scale();
        int smallestWidth = (int)MathF.Ceiling(SmallestWidth * scale) + (outside.Right - outside.Left) - inside.Right;
        int smallestHeight = (int)MathF.Ceiling(SmallestHeight * scale) + (outside.Bottom - outside.Top) - inside.Bottom;

        var next = Resized(_draggedBounds, _dragged, to.X - _draggedFrom.X, to.Y - _draggedFrom.Y, smallestWidth, smallestHeight);
        if (next != new WindowBounds(outside.Left, outside.Top, outside.Right, outside.Bottom))
        {
            SetWindowPos(_window, 0, next.Left, next.Top, next.Width, next.Height, SwpNoZOrder | SwpNoActivate);
        }
    }

    /// <summary>A point a mouse message gives from the inside's corner, as one on the screen.</summary>
    private Point ToScreen(nint clientPoint)
    {
        var point = Unpack(clientPoint);
        ClientToScreen(_window, ref point);
        return point;
    }

    /// <summary>Shows the menu a right click on a title bar opens, with Move, Size and Close, and does what's picked.</summary>
    private void ShowSystemMenu(Point at)
    {
        nint menu = GetSystemMenu(_window, false);
        bool maximized = Maximized;
        EnableMenuItem(menu, ScRestore, maximized ? 0 : MfGrayed);
        EnableMenuItem(menu, ScMove, maximized ? MfGrayed : 0);
        EnableMenuItem(menu, ScSize, maximized ? MfGrayed : 0);
        EnableMenuItem(menu, ScMaximize, maximized ? MfGrayed : 0);
        EnableMenuItem(menu, ScMinimize, 0);
        int picked = TrackPopupMenu(menu, TpmRightButton | TpmReturnCommand, at.X, at.Y, 0, _window, 0);
        if (picked != 0)
        {
            PostMessageW(_window, WmSysCommand, picked, 0);
        }
    }

    private nint ToClient(nint screenPoint)
    {
        var point = Unpack(screenPoint);
        ScreenToClient(_window, ref point);
        return Pack(point);
    }

    /// <summary>Asks to be told when the mouse leaves the maximize button for somewhere outside the window's frame.</summary>
    private void TrackLeaving()
    {
        var track = new TrackMouse { Size = Marshal.SizeOf<TrackMouse>(), Flags = TmeLeave | TmeNonClient, Window = _window };
        TrackMouseEvent(ref track);
    }

    private nint Forward(uint message, nint wParam, nint lParam) => CallWindowProcW(_previous, _window, message, wParam, lParam);

    // Both halves are signed: a monitor left of or above the main one has negative coordinates.
    private static Point Unpack(nint packed) => new() { X = (short)(packed & 0xFFFF), Y = (short)((packed >> 16) & 0xFFFF) };

    private static nint Pack(Point point) => (nint)(((point.Y & 0xFFFF) << 16) | (point.X & 0xFFFF));

    private delegate nint WindowProcedure(nint window, uint message, nint wParam, nint lParam);

    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool WindowVisitor(nint window, nint state);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackMouse
    {
        public int Size;
        public uint Flags;
        public nint Window;
        public uint HoverTime;
    }

    [DllImport("user32.dll")]
    private static extern nint GetWindowLongPtrW(nint window, int index);

    [DllImport("user32.dll")]
    private static extern nint SetWindowLongPtrW(nint window, int index, nint value);

    [DllImport("user32.dll")]
    private static extern nint CallWindowProcW(nint previous, nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out Rect bounds);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint window, out Rect inside);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AdjustWindowRectExForDpi(ref Rect bounds, uint style, [MarshalAs(UnmanagedType.Bool)] bool menu, uint extendedStyle, uint dpi);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(nint window, ref Point point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(nint window, ref Point point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern nint WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsZoomed(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint window, int command);

    [DllImport("user32.dll")]
    private static extern nint GetSystemMenu(nint window, [MarshalAs(UnmanagedType.Bool)] bool revert);

    [DllImport("user32.dll")]
    private static extern int EnableMenuItem(nint menu, uint item, uint state);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window, nint area);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TrackMouseEvent(ref TrackMouse track);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumThreadWindows(uint thread, WindowVisitor visitor, nint state);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(nint window, StringBuilder name, int capacity);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
