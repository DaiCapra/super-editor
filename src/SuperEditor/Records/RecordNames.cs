using SuperEditor.Commands;

namespace SuperEditor.Records;

/// <summary>
/// What the list and the table do with whole records: add, copy, rename and delete them. Each is one command, and one
/// that's refused changes nothing and the status bar says why. It also keeps the id that's being typed for a record.
/// </summary>
public sealed class RecordNames(RecordSession records, ICommandRunner commands) : NameEdits
{
    /// <summary>What a new record is called until it's given a name.</summary>
    public const string NewId = "new";

    /// <summary>The record whose id is being typed, or was last.</summary>
    private RecordFile? _record;

    /// <summary>Starts typing a new id for a record, which is selected. It has its old one to change, or nothing with <paramref name="empty"/>.</summary>
    public void Rename(RecordFile record, bool empty = false)
    {
        Leave();
        records.Unfold(record.Catalog);
        records.Select(record.File, reveal: true);
        if (records.Selected == record.File)
        {
            _record = record;
            Begin(record.File, record.Id, empty);
        }
    }

    /// <summary>The same as for any name, and the id is also taken when the scene shows.</summary>
    protected override void Follow()
    {
        if (records.Showing && records.Selected is null)
        {
            Cancel();
        }
        else if (!records.Showing || records.Selected != Renaming)
        {
            Leave();
        }
    }

    protected override bool Give(string name) =>
        Run($"rename {CommandArguments.Written(_record!.Name)} {CommandArguments.Written(name)}", $"{_record.Catalog}/{name}") is not null;

    /// <summary>Adds a record to a catalog and starts typing its id.</summary>
    public void Add(string catalog)
    {
        Leave();
        string name = $"{catalog}/{Free(catalog, NewId)}";
        if (Run($"add {CommandArguments.Written(name)}", name) is { } record)
        {
            Rename(record, empty: true);
        }
    }

    /// <summary>Copies a record to a free id beside it, and selects the copy.</summary>
    public void Duplicate(RecordFile record)
    {
        Leave();
        string id = Free(record.Catalog, record.Id);
        Run($"copy {CommandArguments.Written(record.Name)} {CommandArguments.Written(id)}", $"{record.Catalog}/{id}");
    }

    /// <summary>Deletes records.</summary>
    public void Remove(IReadOnlyList<RecordFile> gone)
    {
        Leave();
        if (gone.Count > 0)
        {
            Run($"remove {CommandArguments.Written([.. gone.Select(record => record.Name)])}", null);
        }
    }

    /// <summary>Runs a command and selects the record of this name after it, if any. It gives the selected one, or null when it was refused.</summary>
    private RecordFile? Run(string command, string? select)
    {
        if (!commands.Run(command).Ok)
        {
            return null;
        }

        records.RefreshNames();
        if (select is not null)
        {
            records.Reveal(select);
        }

        return records.Open?.Record;
    }

    private string Free(string catalog, string id) =>
        EntityNames.Free(id, records.Of(catalog).Select(listed => listed.Record.Id));
}
