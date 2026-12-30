using Super;

namespace SuperEditor;

/// <summary>The name that's being typed in a list for one of the things in it, such as an entity of the hierarchy.</summary>
public abstract class NameEdits
{
    private string _old = "";
    private bool _entered;

    /// <summary>What the name is for, such as an entity's path, or null when none is being typed.</summary>
    public string? Renaming { get; private set; }

    /// <summary>The name as it's typed so far.</summary>
    public string Typed { get; private set; } = "";

    /// <summary>Whether the list has made the row with the field in it, which it doesn't for one far out of sight.</summary>
    public bool Shows { get; set; }

    /// <summary>Takes what the field has in it now.</summary>
    public void Type(string name) => Typed = name;

    /// <summary>Enter was pressed with this in the field. A name that's refused stays there to be changed.</summary>
    public virtual void Enter(string name)
    {
        Type(name);
        _entered = true;
        if (Finish())
        {
            Cancel();
        }
    }

    /// <summary>The field was left, which takes the name as Enter does. One that's refused is let go.</summary>
    public void Leave()
    {
        if (Renaming is not null)
        {
            Finish();
            Cancel();
        }
    }

    /// <summary>Stops typing a name, and the old one stays.</summary>
    public void Cancel()
    {
        Renaming = null;
        Typed = "";
    }

    /// <summary>Whether the keys belong to a name that's being typed. Escape then gives it up, and does nothing else.</summary>
    public bool TakesKeys(Input input)
    {
        if (Renaming is not null)
        {
            Follow();
        }

        // The Enter that took the name is still pressed in this tick, and would open what's selected.
        bool typing = Renaming is not null || _entered;
        _entered = false;
        if (Renaming is not null && input.Pressed(Key.Escape))
        {
            Cancel();
        }

        return typing;
    }

    /// <summary>Starts typing another name. The field has the old one in it to change, or nothing with <paramref name="empty"/>.</summary>
    protected void Begin(string renaming, string old, bool empty)
    {
        _old = old;
        Shows = false;
        Renaming = renaming;
        Typed = empty ? "" : old;
    }

    /// <summary>Stops typing a name when what it's for is gone, and takes the name when something else is selected.</summary>
    protected abstract void Follow();

    /// <summary>Gives what's being renamed this name, and says whether that was done.</summary>
    protected abstract bool Give(string name);

    /// <summary>Takes the name that was typed, and says whether there's nothing left to do.</summary>
    private bool Finish()
    {
        string name = Typed.Trim();
        return name.Length == 0 || name == _old || Give(name);
    }
}
