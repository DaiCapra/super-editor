using Super;
using SuperEditor.Hierarchy;
using SuperEditor.Keyboard;
using SuperEditor.Settings;

namespace SuperEditor.Records;

/// <summary>The keys while the records show: the ones that move through the records and change the selected ones.</summary>
internal sealed class RecordKeys(Input input, RecordSession records, RecordNames names, CatalogTable table, EditorSettings settings)
{
    /// <summary>Does what the keys ask of the records.</summary>
    public void Update()
    {
        var selected = records.Group.FirstOrDefault(record => record.File == records.Selected);
        input.DoPressed(
            (Shortcuts.SelectAll.In(settings), true, () => records.PickAll(table.Files)),
            (Shortcuts.Delete.In(settings), records.Group.Count > 0, () => names.Remove(records.Group)),
            (Shortcuts.Rename.In(settings), selected is not null, () => names.Rename(selected!)),
            (Shortcuts.Duplicate.In(settings), selected is not null, () => names.Duplicate(selected!)),
            (Key.Down, true, () => Step(1)),
            (Key.Up, true, () => Step(-1)),
            (Key.Escape, true, () => records.Select(null)));
    }

    /// <summary>Goes through the table when that has its rows in an order of its own, and through the list otherwise.</summary>
    private void Step(int step)
    {
        if (HierarchyRows.Step(table.Sorted is not null || table.Filter.Length > 0 ? table.Files : records.Files, records.Selected, step) is { } file)
        {
            records.Select(file, reveal: true);
        }
    }
}
