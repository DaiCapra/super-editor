using SuperEditor.Commands;

namespace SuperEditor.Records;

/// <summary>
/// What the list and the table do with whole records: add, copy, rename and delete them. Each is one command, and one
/// that's refused changes nothing and the status bar says why. It also keeps the id that's being typed for a record.
/// </summary>
public sealed class RecordNames(RecordSession records, ICommandRunner commands) : INameEdits
{
    /// <summary>What a new record is called until it's given a name.</summary>
    public const string NewId = "new";

    /// <summary>The record whose id is being typed, or null when none is.</summary>
    private RecordFile? _renaming;

    /// <summary>The file of the record whose id is being typed, or null when none is.</summary>
    public string? Renaming => _renaming?.File;

    /// <summary>The id as it's typed so far.</summary>
    public string Typed { get; private set; } = "";

    /// <summary>Starts typing a new id for a record, which is selected. It has its old one to change, or nothing with <paramref name="empty"/>.</summary>
    public void Rename(RecordFile record, bool empty = false)
    {
        Leave();
        records.Unfold(record.Catalog);
        records.Select(record.File, reveal: true);
        if (records.Selected == record.File)
        {
            _renaming = record;
            Typed = empty ? "" : record.Id;
        }
    }

    public void Shows()
    {
    }

    public void Type(string name) => Typed = name;

    /// <summary>Enter was pressed with this in the field. An id that's refused stays there to be changed.</summary>
    public void Enter(string name)
    {
        Type(name);
        if (Finish())
        {
            Cancel();
        }
    }

    public void Leave()
    {
        if (_renaming is not null)
        {
            Finish();
            Cancel();
        }
    }

    /// <summary>Stops typing an id, and the record keeps the one it has.</summary>
    public void Cancel()
    {
        _renaming = null;
        Typed = "";
    }

    /// <summary>Stops typing when the record is gone, and takes the id when another record is selected or the scene shows.</summary>
    public void Follow()
    {
        if (_renaming is not { } record)
        {
            return;
        }

        if (records.Showing && records.Selected is null)
        {
            Cancel();
        }
        else if (!records.Showing || records.Selected != record.File)
        {
            Leave();
        }
    }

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

    /// <summary>Gives the record the id that was typed, and says whether there's nothing left to do.</summary>
    private bool Finish()
    {
        var record = _renaming!;
        string id = Typed.Trim();
        return id.Length == 0 || id == record.Id
            || Run($"rename {CommandArguments.Written(record.Name)} {CommandArguments.Written(id)}", $"{record.Catalog}/{id}") is not null;
    }

    /// <summary>Runs a command and selects the record of this name after it, which it gives. Null when it was refused or there's none.</summary>
    private RecordFile? Run(string command, string? select)
    {
        if (!commands.Run(command).Ok)
        {
            return null;
        }

        records.RefreshNames();
        if (select is null)
        {
            return null;
        }

        records.Reveal(select);
        return records.Open?.Record;
    }

    private string Free(string catalog, string id) =>
        EntityNames.Free(id, records.Of(catalog).Select(listed => listed.Record.Id));
}
