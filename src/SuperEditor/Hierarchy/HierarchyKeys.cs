using Super;

namespace SuperEditor.Hierarchy;

/// <summary>The hierarchy's keys: the ones that move through it as through any tree, and the ones that change what's selected.</summary>
internal sealed class HierarchyKeys(Input input, SceneSession session, HierarchyEdits edits)
{
    /// <summary>Does what the keys ask of the hierarchy.</summary>
    public void Update()
    {
        string? selected = session.Selected;
        bool shift = input.Shift();
        input.DoPressed(
            (Key.F2, selected is not null, () => edits.Rename(selected!)),
            (Key.Delete, selected is not null, () => edits.Remove(session.SelectedTops)),
            (Key.A, input.Ctrl(), session.SelectAll),
            (Key.D, selected is not null && input.Ctrl(), () => edits.Duplicate(session.SelectedTops)),
            (Key.G, selected is not null && input.Ctrl(), () => edits.Snap(session.Selection)),
            (Key.Down, true, () => session.SelectRow(1, extend: shift)),
            (Key.Up, true, () => session.SelectRow(-1, extend: shift)),
            (Key.Right, true, session.OpenSelected),
            (Key.Left, true, session.CloseSelected),
            (Key.Escape, true, () => session.Select(null)));
    }
}
