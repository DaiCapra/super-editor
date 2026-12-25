using Super;
using SuperEditor.Hierarchy;

namespace SuperEditor.Records;

/// <summary>The keys while the records show: the ones that move through the records and change the selected ones.</summary>
internal sealed class RecordKeys(Input input, RecordSession records, RecordNames names, CatalogTable table)
{
    /// <summary>Does what the keys ask of the records.</summary>
    public void Update()
    {
        bool control = input.Ctrl();
        var selected = records.Group.FirstOrDefault(record => record.File == records.Selected);
        input.DoPressed(
            (Key.A, control, () => records.PickAll(table.Files)),
            (Key.Delete, records.Group.Count > 0, () => names.Remove(records.Group)),
            (Key.F2, selected is not null, () => names.Rename(selected!)),
            (Key.D, selected is not null && control, () => names.Duplicate(selected!)),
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
