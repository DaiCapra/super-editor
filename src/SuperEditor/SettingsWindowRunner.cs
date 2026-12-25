using Super;
using SuperEditor.Files;
using SuperEditor.Settings;

namespace SuperEditor;

/// <summary>What the editor does for the settings window each tick: its keys, and keeping what was changed in it.</summary>
internal sealed class SettingsWindowRunner(Input input, SettingsStore settings, SettingsWindowState window)
{
    /// <summary>How many ticks pass between saves of the settings while their window is open.</summary>
    private const int SaveEvery = 30;

    /// <summary>Whether the last save failed, so that one failing after another is said only once.</summary>
    private bool _saveFailed;

    /// <summary>
    /// Opens and closes the settings window with its keys, saves what was changed in it, and says whether this tick's
    /// mouse and keys are the window's.
    /// </summary>
    /// <param name="hasKeys">
    /// Whether the keys are the window's to read this tick. They aren't while the command palette is open over it, and
    /// saving goes on all the same.
    /// </param>
    public bool Update(GameTime time, bool hasKeys)
    {
        bool taken = window.TakesTick(hasKeys ? OpenOrClose : () => { });

        // Saving while it's open too, and not only as it closes, keeps a change when the editor is quit with it open.
        // A setting is changed with the window closed as well, such as from the scene view's toolbar.
        if ((taken && !window.Open) || time.Tick % SaveEvery == 0)
        {
            Save();
        }

        return taken;
    }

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

    /// <summary>
    /// Keeps the settings for the next run. A disk that's full or a file that's locked is no reason to lose the editor,
    /// so that's only said, and once, as the next save tries again and may be half a second away.
    /// </summary>
    private void Save()
    {
        try
        {
            settings.Save();
            _saveFailed = false;
        }
        catch (Exception e) when (TextFiles.IsFailure(e))
        {
            if (!_saveFailed)
            {
                Console.Error.WriteLine($"The settings couldn't be saved: {e.Message}");
            }

            _saveFailed = true;
        }
    }
}
