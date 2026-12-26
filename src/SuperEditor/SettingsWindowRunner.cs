using Super;
using SuperEditor.Settings;

namespace SuperEditor;

/// <summary>What the editor does for the settings window each tick: its keys.</summary>
internal sealed class SettingsWindowRunner(Input input, SettingsWindowState window)
{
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
        if (input.Pressed(Key.Comma) && input.Ctrl())
        {
            window.Toggle();
        }
        else if (window.Open && input.Pressed(Key.Escape))
        {
            window.Close();
        }
    }
}
