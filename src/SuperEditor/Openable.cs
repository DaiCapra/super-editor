namespace SuperEditor;

/// <summary>What opens over the window and has the mouse and keys while it does, such as the command palette.</summary>
public abstract class Openable
{
    /// <summary>Whether it was open when the last tick ended.</summary>
    private bool _wasOpen;

    /// <summary>Whether it shows.</summary>
    public bool Open { get; protected set; }

    /// <summary>Opens it at something of its own, such as a page, or else as its keys open it.</summary>
    public abstract void Show(string? at = null);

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

    /// <summary>
    /// Has its keys open or close it, and says whether this tick's mouse and keys are its own. The tick that opens or
    /// closes it is too, so the Escape that closes it does nothing else, and nor does the Enter that ran a command.
    /// </summary>
    public bool TakesTick(Action keys)
    {
        // What's clicked or entered in it, and a click beside it, work before this, so by now it may be closed already.
        bool was = _wasOpen || Open;
        keys();
        _wasOpen = Open;
        return was || Open;
    }
}
