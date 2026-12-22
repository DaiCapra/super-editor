namespace SuperEditor.Settings;

/// <summary>
/// What the settings window has open. The editor keeps it, so the game can open and close the window as well as the
/// window itself, and the page a person was on is still there when they come back.
/// </summary>
public sealed class SettingsWindowState
{
    /// <summary>Whether the window shows.</summary>
    public bool Open { get; private set; }

    /// <summary>The id of the picked page. Null, or a page there isn't, means the first one.</summary>
    public string? Page { get; private set; }

    /// <summary>What's typed in the search field. While there's something in it, the window shows what it finds and no page.</summary>
    public string Query { get; private set; } = "";

    /// <summary>Opens the window with an empty search, on <paramref name="page"/> or else on the page it last showed.</summary>
    public void Show(string? page = null)
    {
        Open = true;
        Page = page ?? Page;
        Query = "";
    }

    public void Close() => Open = false;

    public void Toggle()
    {
        if (Open)
        {
            Close();
        }
        else
        {
            Show();
        }
    }

    /// <summary>Shows a page, which ends a search.</summary>
    public void Pick(string page)
    {
        Page = page;
        Query = "";
    }

    public void Search(string query) => Query = query;
}
