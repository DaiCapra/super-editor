using Super;
using SuperEditor.Keyboard;
using SuperEditor.Settings;

namespace SuperEditor;

/// <summary>What the editor does for the settings window each tick: its keys.</summary>
internal sealed class SettingsWindowRunner(Input input, SettingsWindowState window, SettingsStore settings)
{
    /// <summary>
    /// Takes the keys that are pressed for the shortcut that waits for new ones, and says whether one does. Every key is
    /// that one's meanwhile, so that Ctrl+P can be given to it without opening the palette. Escape leaves it as it was.
    /// </summary>
    public bool Listen()
    {
        if (window.Listening is not { } id || Shortcuts.All.FirstOrDefault(each => each.Id == id) is not { } shortcut)
        {
            return false;
        }

        if (input.Pressed(Key.Escape))
        {
            window.Listen(null);
        }
        else if (KeyChord.Keys.Where(input.Pressed).Select(key => (Key?)key).FirstOrDefault() is { } key)
        {
            if (KeyChord.IsKept(key))
            {
                window.Refuse($"{KeyChord.NameOf(key)} is kept for moving through lists and fields. Press another.");
            }
            else
            {
                var keys = shortcut.IsHeld ? new KeyChord(key) : new KeyChord(key, input.Ctrl(), input.Shift(), input.Alt());
                settings.Change(values => shortcut.Set(values, keys));
                window.Listen(null);
            }
        }

        return true;
    }

    /// <summary>
    /// Opens and closes the settings window with its keys, and says whether this tick's mouse and keys are the
    /// window's.
    /// </summary>
    /// <param name="hasKeys">
    /// Whether the keys are the window's to read this tick. They aren't while the command palette is open over it.
    /// </param>
    public bool Update(bool hasKeys) => window.TakesTick(hasKeys ? OpenOrClose : () => { });

    private void OpenOrClose()
    {
        if (input.Pressed(Shortcuts.Settings.In(settings.Values)))
        {
            window.Toggle();
        }
        else if (window.Open && input.Pressed(Key.Escape))
        {
            window.Close();
        }
    }
}
