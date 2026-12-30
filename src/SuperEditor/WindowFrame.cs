using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using static SuperEditor.WindowsApi;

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

/// <summary>Where a window is on the screen, in pixels. Its fields are those of Windows' own RECT, which fills it in.</summary>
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
    /// <summary>
    /// The smallest the window's inside gets, in interface units: room for the panels at both sides and a scene between
    /// them, and for the log under it.
    /// </summary>
    public const float SmallestWidth = 960f;
    public const float SmallestHeight = 540f;

    /// <summary>
    /// How far down from the top edge still resizes the window, and how far in from a side the top edge is a corner,
    /// in pixels on a screen that isn't scaled. The other edges have the system's own grips, outside the picture.
    /// </summary>
    private const int TopGrip = 5;
    private const int TopCorner = 14;
    private const float UnscaledDpi = 96f;

    private readonly Func<float> _scale;
    private readonly Func<float, float, float, TitleBarPart> _partAt;
    private readonly bool _hasGrip;
    private readonly float _smallestWidth;
    private readonly float _smallestHeight;

    // Windows only holds a pointer to it, so it's kept here for as long as the window is open.
    private readonly WindowProcedure _procedure;
    private nint _previous;
    private nint _window;
    private bool _overMaximize;

    // How the window was before it covered the screen, or null while it doesn't.
    private (nint Style, WindowBounds Bounds, bool Maximized)? _uncovered;

    // The edges being dragged, where the mouse was when it took them, and where the window was then.
    private WindowEdges _dragged;
    private Point _draggedFrom;
    private WindowBounds _draggedBounds;

    /// <param name="scale">How many pixels one unit of the interface covers.</param>
    /// <param name="partAt">What the window's title bar has at a point, given the window's width last. Without it, that's <see cref="TitleBar.PartAt"/>.</param>
    /// <param name="hasGrip">Whether the window has a status bar with a grip in its corner.</param>
    public WindowFrame(
        Func<float> scale,
        Func<float, float, float, TitleBarPart>? partAt = null,
        bool hasGrip = true,
        float smallestWidth = SmallestWidth,
        float smallestHeight = SmallestHeight)
    {
        _scale = scale;
        _partAt = partAt ?? TitleBar.PartAt;
        _hasGrip = hasGrip;
        _smallestWidth = smallestWidth;
        _smallestHeight = smallestHeight;
        _procedure = Procedure;
    }

    /// <summary>Whether the editor draws its own title bar here. Elsewhere the window keeps the system's.</summary>
    public static bool IsSupported => OperatingSystem.IsWindows();

    /// <summary>The window, or zero until <see cref="Attach"/> has found one.</summary>
    public nint Handle => _window;

    public bool Maximized => _window != 0 && IsZoomed(_window);

    /// <summary>
    /// Where the window is and whether it's maximized, or null while there's none, it's minimized or it covers the screen.
    /// </summary>
    public (WindowBounds Bounds, bool Maximized)? Placement =>
        _window != 0 && _uncovered is null && !IsIconic(_window) && GetWindowRect(_window, out var bounds) ? (bounds, Maximized) : null;

    /// <summary>
    /// Puts the window at these bounds, maximized or not. Bounds whose top is on no screen, as when one has been
    /// unplugged, are left alone, as the window couldn't be dragged back. So is a window nobody sees.
    /// </summary>
    public void Place(WindowBounds? bounds, bool maximized)
    {
        if (_window == 0 || !IsWindowVisible(_window))
        {
            return;
        }

        if (bounds is { } to)
        {
            var top = to with { Bottom = to.Top + TopCorner };
            if (MonitorFromRect(ref top, MonitorDefaultToNull) != 0)
            {
                // Twice, as a window that gets to a screen with another scale is resized for it on the way.
                for (int time = 0; time < 2; time++)
                {
                    SetWindowPos(_window, 0, to.Left, to.Top, to.Width, to.Height, SwpNoZOrder | SwpNoActivate);
                }
            }
        }

        if (maximized)
        {
            ShowWindow(_window, SwMaximize);
        }
    }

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
        var (left, top, farRight, bottom) = from;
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
        ShowIcon(window);
        _previous = SetWindowLongPtrW(window, GwlWindowProcedure, Marshal.GetFunctionPointerForDelegate(_procedure));

        // The grips go outside the picture, so the window grows by them and the picture keeps its size.
        uint style = ((uint)(GetWindowLongPtrW(window, GwlStyle) & 0xFFFFFFFF) & ~WsPopup) | WsOverlappedWindow;
        GetWindowRect(window, out var bounds);
        var outer = bounds;
        AdjustWindowRectExForDpi(ref outer, style, false, 0, GetDpiForWindow(window));
        SetWindowLongPtrW(window, GwlStyle, (nint)style);
        SetWindowPos(window, 0, outer.Left, bounds.Top, outer.Width, outer.Bottom - bounds.Top, SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
    }

    /// <summary>
    /// Has the window cover all of the screen it's on, the taskbar too and with no border, or puts it back as it was.
    /// It's to be called every tick, as it does nothing while the window already is that way.
    /// </summary>
    public void Cover(bool on)
    {
        if (_window == 0 || on == _uncovered is not null || IsIconic(_window))
        {
            return;
        }

        if (on)
        {
            bool maximized = Maximized;
            if (maximized)
            {
                ShowWindow(_window, SwRestore);
            }

            var screen = new MonitorDetails { Size = Marshal.SizeOf<MonitorDetails>() };
            nint style = GetWindowLongPtrW(_window, GwlStyle);
            GetWindowRect(_window, out var bounds);
            if (!GetMonitorInfoW(MonitorFromRect(ref bounds, MonitorDefaultToNearest), ref screen))
            {
                return;
            }

            _uncovered = (style, bounds, maximized);
            _dragged = WindowEdges.None;
            SetWindowLongPtrW(_window, GwlStyle, style & ~(nint)WsOverlappedWindow);
            var all = screen.Monitor;
            SetWindowPos(_window, 0, all.Left, all.Top, all.Width, all.Height, SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
        }
        else
        {
            var (style, to, maximized) = _uncovered!.Value;
            _uncovered = null;
            SetWindowLongPtrW(_window, GwlStyle, style);
            SetWindowPos(_window, 0, to.Left, to.Top, to.Width, to.Height, SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
            if (maximized)
            {
                ShowWindow(_window, SwMaximize);
            }
        }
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

    /// <summary>
    /// Puts the editor's icon on the window, for the taskbar and Alt+Tab. GLFW gives its windows the system's stock icon
    /// and not the one built into the program. Started some other way than from its own program, the editor has no icon
    /// to load and the window keeps the stock one.
    /// </summary>
    private static void ShowIcon(nint window)
    {
        nint module = GetModuleHandleW(null);
        nint big = LoadImageW(module, ProgramIcon, ImageIcon, GetSystemMetrics(SmIconWidth), GetSystemMetrics(SmIconHeight), LrShared);
        nint small = LoadImageW(module, ProgramIcon, ImageIcon, GetSystemMetrics(SmSmallIconWidth), GetSystemMetrics(SmSmallIconHeight), LrShared);
        if (big != 0)
        {
            SendMessageW(window, WmSetIcon, IconBig, big);
        }

        if (small != 0)
        {
            SendMessageW(window, WmSetIcon, IconSmall, small);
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
        // The game that plays inside the window has the keyboard after a click in it. Windows leaves it there when the
        // window round it is clicked, as that's in front already.
        if (message is WmLeftDown or WmRightDown or WmMiddleDown or WmSideDown && GetFocus() != window)
        {
            SetFocus(window);
        }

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
        var bounds = Marshal.PtrToStructure<WindowBounds>(lParam);
        nint result = Forward(message, wParam, lParam);
        var inside = Marshal.PtrToStructure<WindowBounds>(lParam);
        int grip = IsZoomed(window) ? inside.Left - bounds.Left : 0;
        Marshal.StructureToPtr(inside with { Top = bounds.Top + grip }, lParam, false);
        return result;
    }

    /// <summary>What Windows should take a point inside the window for, given in screen coordinates.</summary>
    private nint HitAt(nint screenPoint)
    {
        // The game has all of a window that covers the screen: there's no title bar to hold and no edge to drag.
        if (_uncovered is not null)
        {
            return HitClient;
        }

        var point = Unpack(ToClient(screenPoint));
        GetClientRect(_window, out var inside);
        bool resizes = !Maximized;
        float zoom = GetDpiForWindow(_window) / UnscaledDpi;
        if (resizes && point.Y < TopGrip * zoom)
        {
            float corner = TopCorner * zoom;
            return point.X < corner ? HitTopLeft : point.X >= inside.Right - corner ? HitTopRight : HitTop;
        }

        float scale = _scale();
        if (resizes && _hasGrip && StatusBar.IsGrip(point.X / scale, point.Y / scale, inside.Right / scale, inside.Bottom / scale))
        {
            return HitBottomRight;
        }

        return _partAt(point.X / scale, point.Y / scale, inside.Right / scale) switch
        {
            TitleBarPart.Handle => HitCaption,
            TitleBarPart.Maximize => HitMaximize,
            _ => HitClient,
        };
    }

    /// <summary>Takes hold of some of the window's edges, which follow the mouse until its button is let go.</summary>
    private void StartDrag(WindowEdges edges, Point from)
    {
        _dragged = edges;
        _draggedFrom = from;
        GetWindowRect(_window, out _draggedBounds);

        // The mouse is this window's until the button is let go, wherever it goes.
        SetCapture(_window);
    }

    private void Drag(Point to)
    {
        // The smallest size is the inside's, and the window is bigger than its inside by the grips round it.
        GetWindowRect(_window, out var outside);
        GetClientRect(_window, out var inside);
        float scale = _scale();
        int smallestWidth = (int)MathF.Ceiling(_smallestWidth * scale) + outside.Width - inside.Width;
        int smallestHeight = (int)MathF.Ceiling(_smallestHeight * scale) + outside.Height - inside.Height;

        var next = Resized(_draggedBounds, _dragged, to.X - _draggedFrom.X, to.Y - _draggedFrom.Y, smallestWidth, smallestHeight);
        if (next != outside)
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
}
