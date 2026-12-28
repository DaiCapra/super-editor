using Super;
using Super.Ui;
using SuperEditor.Keyboard;
using SuperEditor.Settings;

namespace SuperEditor.Records;

/// <summary>
/// What a click or a menu on a record does, the same in the list and in the table: a click selects it, with Ctrl it adds
/// it to the ones selected or takes it out, and with Shift it selects all from the last one clicked.
/// </summary>
public sealed class RecordClicks(Input input, RecordSession records, RecordNames names, EditorSettings settings)
{
    /// <param name="shown">The files that show round it, in their order, which Shift goes through.</param>
    public void Click(RecordFile record, string[] shown)
    {
        if (input.Shift())
        {
            records.PickTo(record.File, shown);
        }
        else if (input.Ctrl())
        {
            records.Pick(record.File);
        }
        else
        {
            records.Select(record.File);
        }
    }

    /// <summary>The keys that the menu shows, for what has the menu to make it again when they change.</summary>
    public (KeyChord? Rename, KeyChord? Duplicate, KeyChord? Delete) MenuKeys =>
        (Shortcuts.Rename.In(settings), Shortcuts.Duplicate.In(settings), Shortcuts.Delete.In(settings));

    /// <summary>What can be done with a record. On one of several that are selected, Delete is of them all.</summary>
    public MenuItem[] Menu(ListedRecord listed)
    {
        var record = listed.Record;
        var all = records.Picked.Contains(record.File) && records.Picked.Count > 1 ? records.Group : [record];
        return
        [
            new MenuItem("Rename", () => names.Rename(record)) { Shortcut = MenuKeys.Rename?.ToString(), Disabled = !listed.Readable },
            new MenuItem("Duplicate", () => names.Duplicate(record)) { Shortcut = MenuKeys.Duplicate?.ToString(), Disabled = !listed.Readable },
            MenuItem.Divider,
            new MenuItem(all.Count == 1 ? "Delete" : $"Delete {all.Count} records", () => names.Remove(all)) { Shortcut = MenuKeys.Delete?.ToString(), Destructive = true, Disabled = !listed.Readable },
        ];
    }
}
