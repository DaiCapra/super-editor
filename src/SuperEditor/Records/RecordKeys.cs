using Super;
using SuperEditor.Forms;

namespace SuperEditor.Records;

/// <summary>The keys while the records show: the ones that move through the records and change the selected ones, and Escape in a field, which gives up an edit.</summary>
internal sealed class RecordKeys(Input input, RecordSession records, FieldEdits edits, RecordNames names, CatalogTable table)
{
    /// <summary>Whether the keys belong to an id that's being typed. Escape then gives it up, and does nothing else.</summary>
    public bool Rename()
    {
        names.Follow();
        if (names.Renaming is null)
        {
            return false;
        }

        if (input.Pressed(Key.Escape))
        {
            names.Cancel();
        }

        return true;
    }

    /// <summary>Whether the keys belong to a field of the form.</summary>
    public bool Type()
    {
        if (!edits.Typing)
        {
            return false;
        }

        if (input.Pressed(Key.Escape))
        {
            edits.Cancel();
        }

        return true;
    }

    /// <summary>Does what the keys ask of the records.</summary>
    public void Update()
    {
        if (Edit())
        {
            return;
        }

        if (input.Pressed(Key.Down))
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
        if (table.Sorted is not null || table.Filter.Length > 0)
        {
            records.SelectRow(step, [.. table.Rows.Select(row => row.Record.File)]);
        }
        else
        {
            records.SelectRow(step);
        }
    }

    private bool Edit()
    {
        bool control = input.Down(Key.LeftControl) || input.Down(Key.RightControl);
        if (control && input.Pressed(Key.A))
        {
            records.PickAll([.. table.Rows.Select(row => row.Record.File)]);
            return true;
        }

        if (records.Group.Count == 0)
        {
            return false;
        }

        if (input.Pressed(Key.Delete))
        {
            names.Remove(records.Group);
            return true;
        }

        if (records.Group.FirstOrDefault(record => record.File == records.Selected) is not { } selected)
        {
            return false;
        }

        if (input.Pressed(Key.F2))
        {
            names.Rename(selected);
        }
        else if (control && input.Pressed(Key.D))
        {
            names.Duplicate(selected);
        }
        else
        {
            return false;
        }

        return true;
    }
}
