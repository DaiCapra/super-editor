using Super;
using SuperEditor.Keyboard;
using SuperEditor.Settings;

namespace SuperEditor.Palette;

/// <summary>
/// The command palette's keys: what opens and closes it, and what moves through its list. Enter isn't one of them, as
/// the box takes that itself.
/// </summary>
public sealed class CommandPaletteKeys(Input input, CommandPaletteState palette, EditorSettings settings)
{
    /// <summary>How many seconds an arrow is held before it moves on by itself.</summary>
    private const float RepeatAfter = 0.4f;

    /// <summary>How many seconds go by between two rows while it does.</summary>
    private const float RepeatEvery = 0.05f;

    /// <summary>The arrow that was pressed in the open palette and is still held, or null when none is.</summary>
    private Key? _held;

    private float _untilRepeat;

    /// <summary>Does what the keys ask of the palette, and says whether this tick's mouse and keys are the palette's.</summary>
    public bool Update(GameTime time) => palette.TakesTick(() =>
    {
        if (Toggles())
        {
            palette.Toggle();
        }
        else if (palette.Open)
        {
            StepOrClose(time);
        }

        _held = palette.Open ? _held : null;
    });

    /// <summary>
    /// Whether either of the palette's shortcuts was pressed. A focused text field, such as one of the properties, keeps
    /// Ctrl+P from the editor but not a function key, so F1 opens the palette from there too.
    /// </summary>
    private bool Toggles() => Toggles(Shortcuts.Palette) || Toggles(Shortcuts.PaletteToo);

    /// <summary>The palette's own box shares its keys, so one that writes in it can't close it as well.</summary>
    private bool Toggles(Shortcut shortcut) =>
        shortcut.In(settings) is { } keys && !(palette.Open && keys.Types) && input.Pressed(keys);

    private void StepOrClose(GameTime time)
    {
        Key? pressed = input.Pressed(Key.Down) ? Key.Down : input.Pressed(Key.Up) ? Key.Up : null;
        _held = pressed ?? (_held is { } held && input.Down(held) ? held : null);
        if (pressed is not null)
        {
            Step();
            _untilRepeat = RepeatAfter;
        }
        else if (input.Pressed(Key.Escape))
        {
            palette.Close();
        }
        else if (_held is not null)
        {
            // The engine tells a game of a key going down, but not that it repeats.
            _untilRepeat -= time.TickSeconds;
            if (_untilRepeat <= 0f)
            {
                Step();
                _untilRepeat += RepeatEvery;
            }
        }
    }

    private void Step() => palette.Step(_held == Key.Down ? 1 : -1);
}
