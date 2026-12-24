using Super;
using SuperEditor.Forms;

namespace SuperEditor.Records;

/// <summary>The keys while the records show: the ones that move through the list, and Escape in a field, which gives up an edit.</summary>
internal sealed class RecordKeys(Input input, RecordSession records, FieldEdits edits)
{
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

    /// <summary>Does what the keys ask of the list.</summary>
    public void Update()
    {
        if (input.Pressed(Key.Down))
        {
            records.SelectRow(1);
        }
        else if (input.Pressed(Key.Up))
        {
            records.SelectRow(-1);
        }
        else if (input.Pressed(Key.Escape))
        {
            records.Select(null);
        }
    }
}
