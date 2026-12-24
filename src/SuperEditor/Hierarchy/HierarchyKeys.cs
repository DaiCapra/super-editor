using Super;

namespace SuperEditor.Hierarchy;

/// <summary>The hierarchy's keys: the ones that move through it as through any tree, and the ones that change what's selected.</summary>
internal sealed class HierarchyKeys(Input input, SceneSession session, HierarchyEdits edits)
{
    /// <summary>Does what the keys ask of the hierarchy.</summary>
    public void Update()
    {
        string? selected = session.Selected;
        if (selected is not null && input.Pressed(Key.F2))
        {
            edits.Rename(selected);
        }
        else if (selected is not null && input.Pressed(Key.Delete))
        {
            edits.Remove(selected);
        }
        else if (selected is not null && input.Pressed(Key.D) && input.Ctrl())
        {
            edits.Duplicate(selected);
        }
        else if (input.Pressed(Key.Down))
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
}
