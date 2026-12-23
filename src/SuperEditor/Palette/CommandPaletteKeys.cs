using Super;

namespace SuperEditor.Palette;

/// <summary>
/// The command palette's keys: what opens and closes it, and what moves through its list. Enter isn't one of them, as
/// the box takes that itself.
/// </summary>
internal sealed class CommandPaletteKeys(Input input, CommandPaletteState palette)
{
    /// <summary>How many seconds an arrow is held before it moves on by itself.</summary>
    private const float RepeatAfter = 0.4f;

    /// <summary>How many seconds go by between two rows while it does.</summary>
    private const float RepeatEvery = 0.05f;

    /// <summary>Whether the palette was open when the last tick ended.</summary>
    private bool _wasOpen;

    /// <summary>The arrow that was pressed in the open palette and is still held, or null when none is.</summary>
    private Key? _held;

    private float _untilRepeat;

    /// <summary>
    /// Does what the keys ask of the palette, and says whether this tick's mouse and keys are the palette's. The tick
    /// that opens or closes it is the palette's too, so the Escape that closes it does nothing else, and nor does the
    /// Enter that ran a command.
    /// </summary>
    public bool Update(GameTime time)
    {
        // Enter, a picked row and a click beside it work before this, so by now it may be closed already.
        bool was = _wasOpen || palette.Open;
        if (Toggles())
        {
            palette.Toggle();
        }
        else if (palette.Open)
        {
            StepOrClose(time);
        }

        _held = palette.Open ? _held : null;
        _wasOpen = palette.Open;
        return was || _wasOpen;
    }

    /// <summary>
    /// Whether Ctrl+P or F1 was pressed. A focused text field, such as one of the properties, keeps Ctrl+P from the
    /// editor but not a function key, so F1 opens the palette from there too.
    /// </summary>
    private bool Toggles() =>
        input.Pressed(Key.F1) || (input.Pressed(Key.P) && (input.Down(Key.LeftControl) || input.Down(Key.RightControl)));

    private void StepOrClose(GameTime time)
    {
        if (input.Pressed(Key.Down))
        {
            Press(Key.Down);
        }
        else if (input.Pressed(Key.Up))
        {
            Press(Key.Up);
        }
        else if (input.Pressed(Key.Escape))
        {
            palette.Close();
        }
        else if (_held is { } key)
        {
            Hold(key, time);
        }
    }

    private void Press(Key key)
    {
        Step(key);
        _held = key;
        _untilRepeat = RepeatAfter;
    }

    /// <summary>Moves on through the list while an arrow is held. The engine tells a game of a key going down, but not that it repeats.</summary>
    private void Hold(Key key, GameTime time)
    {
        if (!input.Down(key))
        {
            _held = null;
            return;
        }

        _untilRepeat -= time.TickSeconds;
        if (_untilRepeat <= 0f)
        {
            Step(key);
            _untilRepeat += RepeatEvery;
        }
    }

    private void Step(Key key) => palette.Step(key == Key.Down ? 1 : -1);
}
