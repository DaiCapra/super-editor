using System.Runtime.InteropServices;
using SuperEditor.Keyboard;
using static SuperEditor.WindowsApi;

namespace SuperEditor.Play;

/// <summary>The place in the editor's window that a game opens its own window inside. A test puts its own in place of the system's.</summary>
public interface IGameHost
{
    /// <summary>Whether a game can open inside another program's window on this system.</summary>
    bool IsSupported { get; }

    /// <summary>Whether a game's window is inside and the game answers there. One that has begun to close has hidden it.</summary>
    bool HasGame { get; }

    /// <summary>The window to give the game to open inside, or zero when there's none, such as in a screenshot.</summary>
    nint Open();

    /// <summary>A window no one sees, for a game that's loaded before it's played to open inside, or zero when there's none.</summary>
    nint OpenWaiting();

    /// <summary>Has the game that waits come into the place, as soon as it answers. Returns whether there's a place for it.</summary>
    bool TakeWaiting();

    /// <summary>Asks the game that waits to close. Returns whether that can be asked at all. It may have no window yet. Any thread can call it.</summary>
    bool CloseWaiting();

    /// <summary>Asks the game in the place to close. Returns whether there's one.</summary>
    bool CloseGame();

    /// <summary>
    /// Keeps the place, and the game in it, at these bounds in pixels from the corner of the editor's inside, and shows
    /// or hides it. While it's hidden the game plays on. It's called every tick.
    /// </summary>
    void Place(WindowBounds bounds, bool shown);

    /// <summary>Gives the game the keyboard, unless another program is in front.</summary>
    void Focus();

    /// <summary>
    /// Whether these keys are down, or were for a moment since the last call, whichever window has the keyboard.
    /// </summary>
    bool Holds(KeyChord keys);

    /// <summary>Whether the game has the keyboard, and the editor's window is told of no keys.</summary>
    bool HasKeyboard { get; }
}

/// <summary>
/// The place a game plays in on Windows: a window of the editor's own, inside the editor's, whose handle the game gets
/// as <c>--parent-window</c>. The game's window goes inside it and the editor sizes both. The system shows a window
/// inside another over all that the other draws, so nothing of the interface can show on top of the game: whoever has a
/// menu open there hides the game meanwhile.
/// </summary>
public sealed class GameHost : IGameHost
{
    private const string KindName = "SuperEditorGameHost";

    /// <summary>The colour of the place before the game has drawn, which is <see cref="GameViewPane.Backdrop"/> as Windows writes one.</summary>
    private const uint Background = 0x00100E0D;

    // Windows only holds a pointer to it, so it's kept for as long as the editor runs.
    private static readonly WindowProcedure Procedure = DefWindowProcW;
    private static bool _registered;

    // Kept for the same reason.
    private readonly MessageAnswer _answer;
    private readonly Func<nint> _owner;
    private readonly Lock _fitting = new();

    private nint _place;
    private WindowBounds _bounds;
    private bool _shown;

    // The game's window that was asked for an answer, and the one that has given it.
    private nint _asked;
    private nint _answered;

    /// <summary>The game's window and the size it was last given.</summary>
    private (nint Window, int Width, int Height) _fitted;

    /// <summary>Whether the game that waits is to come in here.</summary>
    private bool _taking;

    // Whether the editor was in front at the last tick, and whether the game had the keyboard when it last was.
    private bool _inFront;
    private bool _played;

    /// <param name="owner">The editor's window, or zero while there's none.</param>
    public GameHost(Func<nint> owner)
    {
        _owner = owner;
        _answer = (window, _, _, _) => _answered = window;
    }

    public bool IsSupported => OperatingSystem.IsWindows();

    public bool HasGame => Game is var game and not 0 && game == _answered && (GetWindowLongPtrW(game, GwlStyle) & WsVisible) != 0;

    private nint Game => _place == 0 ? 0 : GetWindow(_place, GwChild);

    public nint Open()
    {
        if (!IsSupported || _owner() is not (var window and not 0) || !GlfwMark.Rename(window))
        {
            return 0;
        }

        _taking = false;
        if (_place == 0 || !IsWindow(_place))
        {
            Register();
            _place = CreateWindowExW(0, KindName, "", WsChild | WsClipChildren | WsClipSiblings,
                _bounds.Left, _bounds.Top, _bounds.Width, _bounds.Height, window, 0, GetModuleHandleW(null), 0);
            _shown = false;
        }

        return _place;
    }

    public nint OpenWaiting()
    {
        if (!IsSupported || _owner() == 0)
        {
            return 0;
        }

        Register();
        return _bounds is { Width: > 0, Height: > 0 } ? WaitingRoom.Open(KindName, _bounds.Width, _bounds.Height) : WaitingRoom.Open(KindName, 1280, 720);
    }

    public bool TakeWaiting() => _taking = Open() != 0;

    public bool CloseWaiting()
    {
        if (WaitingRoom.Game is var game and not 0)
        {
            PostMessageW(game, WmClose, 0, 0);
        }

        return IsSupported;
    }

    public bool CloseGame() => Game is var game and not 0 && PostMessageW(game, WmClose, 0, 0);

    public void Place(WindowBounds bounds, bool shown)
    {
        bool moved = bounds != _bounds;
        _bounds = bounds;
        if (_place == 0)
        {
            return;
        }

        if (moved)
        {
            SetWindowPos(_place, 0, bounds.Left, bounds.Top, bounds.Width, bounds.Height, SwpNoZOrder | SwpNoActivate);
        }

        // A game opens its window before it loads, and answers nothing meanwhile. Showing it then would hold up the
        // editor too until it's done, so it's asked for a sign of life first. Moving it here would as well.
        if (_taking && WaitingRoom.Game is var waiting and not 0 && waiting == _answered)
        {
            _taking = false;
            SetParent(waiting, _place);
        }

        if ((_taking ? WaitingRoom.Game : Game) is var game and not 0 && game != _asked)
        {
            _asked = game;
            _answered = 0;
            SendMessageCallbackW(game, WmNull, 0, 0, _answer, 0);
        }

        var fitted = (Game, bounds.Width, bounds.Height);
        if (fitted.Game != 0 && fitted != _fitted)
        {
            _fitted = fitted;
            Task.Run(Fit);
        }

        if (shown != _shown)
        {
            _shown = shown;
            ShowWindow(_place, shown ? SwShowInactive : SwHide);
            if (!shown)
            {
                ReturnFocus();
            }
        }

        FollowFocus();
    }

    public void Focus()
    {
        var game = Game;
        if (game == 0 || GetForegroundWindow() != _owner())
        {
            return;
        }

        // A thread can only give the keyboard to a window whose input it shares, and the game has its own thread.
        uint own = GetCurrentThreadId();
        uint its = GetWindowThreadProcessId(game, out _);
        bool joined = its != 0 && its != own && AttachThreadInput(own, its, true);
        SetFocus(game);
        if (joined)
        {
            AttachThreadInput(own, its, false);
        }
    }

    public bool HasKeyboard => Game is var game and not 0 && GetForegroundWindow() == _owner() && GetFocus() == game;

    public bool Holds(KeyChord keys)
    {
        // Windows also tells of a press since it was last asked, for one that began and ended between two ticks.
        bool down = WindowsKeys.Of(keys.Key) is var code and not 0 && GetAsyncKeyState(code) != 0;
        return down
            && Held(WindowsKeys.Ctrl) == keys.Ctrl
            && Held(WindowsKeys.Shift) == keys.Shift
            && Held(WindowsKeys.Alt) == keys.Alt;

        static bool Held(int key) => GetAsyncKeyState(key) < 0;
    }

    /// <summary>
    /// Makes the game's window as big as its place. The game takes a while to follow, and one that's loading does nothing
    /// before it's done. Windows only lets a thread go on meanwhile when it doesn't share its input with the game, as the
    /// editor's does, so this runs on another.
    /// </summary>
    private void Fit()
    {
        // One at a time, each with the size the place has by then, so the last one is right.
        lock (_fitting)
        {
            if (Game is var game and not 0 && GetClientRect(_place, out var inside))
            {
                SetWindowPos(game, 0, 0, 0, inside.Width, inside.Height, SwpNoZOrder | SwpNoActivate | SwpAsync);
            }
        }
    }

    /// <summary>
    /// Gives the game the keyboard back when someone returns from another program they went to while playing. Windows
    /// gives it to the editor's window then. A click in that takes it from the game again, see <see cref="WindowFrame"/>.
    /// </summary>
    private void FollowFocus()
    {
        bool inFront = GetForegroundWindow() == _owner();
        if (inFront && !_inFront && _played && _shown)
        {
            Focus();
        }
        else if (inFront)
        {
            _played = Game is var game and not 0 && GetFocus() == game;
        }

        _inFront = inFront;
    }

    /// <summary>Gives the editor the keyboard, which otherwise stays with a window that's hidden or gone.</summary>
    private void ReturnFocus()
    {
        if (_owner() is var window and not 0 && GetForegroundWindow() == window && GetFocus() != window)
        {
            SetFocus(window);
        }
    }

    private static void Register()
    {
        if (_registered)
        {
            return;
        }

        var kind = new WindowKind
        {
            Size = Marshal.SizeOf<WindowKind>(),
            Procedure = Marshal.GetFunctionPointerForDelegate(Procedure),
            Module = GetModuleHandleW(null),
            Background = CreateSolidBrush(Background),
            Name = KindName,
        };
        RegisterClassExW(ref kind);
        _registered = true;
    }
}
