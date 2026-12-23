using Super;

namespace SuperEditor.Hierarchy;

/// <summary>The hierarchy's keys: the ones that move through it as through any tree, and the ones that change what's selected.</summary>
internal sealed class HierarchyKeys(Input input, SceneSession session, HierarchyEdits edits)
{
    /// <summary>
    /// Whether the keys belong to a name that's being typed. Escape then gives it up, and does nothing else.
    /// </summary>
    public bool Rename()
    {
        edits.Follow();
        if (edits.Renaming is null)
        {
            return false;
        }

        if (input.Pressed(Key.Escape))
        {
            edits.Cancel();
        }

        return true;
    }

    /// <summary>Does what the keys ask of the hierarchy.</summary>
    public void Update()
    {
        if (session.Selected is { } selected && Edit(selected))
        {
            return;
        }

        if (input.Pressed(Key.Down))
        {
            session.SelectRow(1);
        }
        else if (input.Pressed(Key.Up))
        {
            session.SelectRow(-1);
        }
        else if (input.Pressed(Key.Right))
        {
            session.OpenSelected();
        }
        else if (input.Pressed(Key.Left))
        {
            session.CloseSelected();
        }
        else if (input.Pressed(Key.Escape))
        {
            session.Select(null);
        }
    }

    private bool Edit(string selected)
    {
        if (input.Pressed(Key.F2))
        {
            edits.Rename(selected);
        }
        else if (input.Pressed(Key.Delete))
        {
            edits.Remove(selected);
        }
        else if (input.Pressed(Key.D) && (input.Down(Key.LeftControl) || input.Down(Key.RightControl)))
        {
            edits.Duplicate(selected);
        }
        else
        {
            return false;
        }

        return true;
    }
}
