using Super;

namespace SuperEditor.Hierarchy;

/// <summary>The hierarchy's keys: the ones that move through it as through any tree, and the ones that change what's selected.</summary>
internal sealed class HierarchyKeys(Input input, SceneSession session, HierarchyEdits edits)
{
    /// <summary>Does what the keys ask of the hierarchy.</summary>
    public void Update()
    {
        string? selected = session.Selected;
        input.DoPressed(
            (Key.F2, selected is not null, () => edits.Rename(selected!)),
            (Key.Delete, selected is not null, () => edits.Remove(selected!)),
            (Key.D, selected is not null && input.Ctrl(), () => edits.Duplicate(selected!)),
            (Key.Down, true, () => session.SelectRow(1)),
            (Key.Up, true, () => session.SelectRow(-1)),
            (Key.Right, true, session.OpenSelected),
            (Key.Left, true, session.CloseSelected),
            (Key.Escape, true, () => session.Select(null)));
    }
}
