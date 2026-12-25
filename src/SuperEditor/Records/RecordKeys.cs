using Super;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;

namespace SuperEditor.Records;

/// <summary>The keys while the records show: the ones that move through the records and change the selected ones, and Escape in a field, which gives up an edit.</summary>
internal sealed class RecordKeys(Input input, RecordSession records, FieldEdits edits, RecordNames names, CatalogTable table)
{
    /// <summary>Whether the keys belong to a field of the form. Escape then gives up what's typed there, and does nothing else.</summary>
    public bool Type()
    {
        bool typing = edits.Typing;
        if (typing && input.Pressed(Key.Escape))
        {
            edits.Cancel();
        }

        return typing;
    }

    /// <summary>Does what the keys ask of the records.</summary>
    public void Update()
    {
        bool control = input.Ctrl();
        var selected = records.Group.FirstOrDefault(record => record.File == records.Selected);
        if (control && input.Pressed(Key.A))
        {
            records.PickAll(table.Files);
        }
        else if (records.Group.Count > 0 && input.Pressed(Key.Delete))
        {
            names.Remove(records.Group);
        }
        else if (selected is not null && input.Pressed(Key.F2))
        {
            names.Rename(selected);
        }
        else if (selected is not null && control && input.Pressed(Key.D))
        {
            names.Duplicate(selected);
        }
        else if (input.Pressed(Key.Down))
        {
            Step(1);
        }
        else if (input.Pressed(Key.Up))
        {
            Step(-1);
        }
        else if (input.Pressed(Key.Escape))
        {
            records.Select(null);
        }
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
