namespace SuperEditor.Settings;

/// <summary>
/// What the settings window has open. The editor keeps it, so the game can open and close the window as well as the
/// window itself, and the page a person was on is still there when they come back.
/// </summary>
public sealed class SettingsWindowState : Openable
{
    private string? _listening;

    /// <summary>The id of the picked page. Null, or a page there isn't, means the first one.</summary>
    public string? Page { get; private set; }

    /// <summary>What's typed in the search field. While there's something in it, the window shows what it finds and no page.</summary>
    public string Query { get; private set; } = "";

    /// <summary>The id of the shortcut whose new keys are waited for, or null while none is.</summary>
    public string? Listening => Open ? _listening : null;

    /// <summary>Why the keys pressed last can't be the shortcut's, until others are pressed. Null when they could.</summary>
    public string? Refusal { get; private set; }

    /// <summary>Opens the window with an empty search, on <paramref name="page"/> or else on the page it last showed.</summary>
    public override void Show(string? page = null)
    {
        Open = true;
        Page = page ?? Page;
        Search("");
    }

    /// <summary>Shows a page, which ends a search.</summary>
    public void Pick(string page)
    {
        Page = page;
        Search("");
    }

    public void Search(string query)
    {
        Query = query;
        Listen(null);
    }

    /// <summary>Waits for the new keys of the shortcut with this id, or for none any more.</summary>
    public void Listen(string? shortcut)
    {
        _listening = shortcut;
        Refusal = null;
    }

    /// <summary>Says why the keys that were pressed can't be used, and waits on for others.</summary>
    public void Refuse(string why) => Refusal = why;
}
