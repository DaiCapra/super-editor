using Super;
using SuperEditor.Keyboard;
using SuperEditor.Settings;

namespace SuperEditor.Hierarchy;

/// <summary>The hierarchy's keys: the ones that move through it as through any tree, and the ones that change what's selected.</summary>
internal sealed class HierarchyKeys(Input input, SceneSession session, HierarchyTree rows, HierarchyEdits edits, EditorSettings settings)
{
    /// <summary>Does what the keys ask of the hierarchy.</summary>
    public void Update()
    {
        string? selected = session.Selected;
        bool shift = input.Shift();
        input.DoPressed(
            (Shortcuts.Rename.In(settings), selected is not null, () => edits.Rename(selected!)),
            (Shortcuts.Delete.In(settings), selected is not null, () => edits.Remove(session.SelectedTops)),
            (Shortcuts.SelectAll.In(settings), true, session.SelectAll),
            (Shortcuts.Duplicate.In(settings), selected is not null, () => edits.Duplicate(session.SelectedTops)),
            (Shortcuts.Snap.In(settings), selected is not null, () => edits.Snap(session.Selection)),
            (Key.Down, true, () => rows.Step(1, extend: shift)),
            (Key.Up, true, () => rows.Step(-1, extend: shift)),
            (Key.Right, true, rows.Open),
            (Key.Left, true, rows.Close),
            (Key.Escape, true, rows.SelectNone));
    }
}
