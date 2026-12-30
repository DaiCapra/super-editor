namespace SuperEditor.Remembering;

/// <summary>Where the editor's window was, in pixels on the screen. All zero until a window has been somewhere.</summary>
public sealed class KeptWindow
{
    public int Left { get; set; }

    public int Top { get; set; }

    public int Right { get; set; }

    public int Bottom { get; set; }

    public bool Maximized { get; set; }
}

/// <summary>
/// Follows where the window is, and keeps it for the next run once it has stayed there a while, so a drag doesn't write
/// the file the whole way.
/// </summary>
public sealed class WindowKeeper(Remembered<KeptWindow> kept)
{
    /// <summary>How many ticks a window stays in a place before that's kept: half a second.</summary>
    public const int Settle = 60;

    private (WindowBounds Bounds, bool Maximized) _seen;
    private int _stayed;

    /// <summary>Where the window was last time, or null for no size. A maximized one goes back to these bounds when it's restored.</summary>
    public WindowBounds? Bounds => kept.Value is { } window && window.Right > window.Left && window.Bottom > window.Top
        ? new WindowBounds(window.Left, window.Top, window.Right, window.Bottom)
        : null;

    public bool Maximized => kept.Value.Maximized;

    /// <summary>Takes where the window is on this tick. A minimized window is nowhere and isn't told of.</summary>
    public void Follow(WindowBounds bounds, bool maximized)
    {
        if (_seen != (bounds, maximized))
        {
            _seen = (bounds, maximized);
            _stayed = 0;
            return;
        }

        // A maximized window's bounds are the screen's, so the ones it had before stay.
        var keeps = maximized ? Bounds ?? default : bounds;
        if (++_stayed != Settle || (keeps == (Bounds ?? default) && maximized == Maximized))
        {
            return;
        }

        kept.Change(window =>
        {
            (window.Left, window.Top, window.Right, window.Bottom) = (keeps.Left, keeps.Top, keeps.Right, keeps.Bottom);
            window.Maximized = maximized;
        });
    }
}
