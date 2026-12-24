using System.Globalization;
using System.Text.Json;
using SuperEditor.Commands;

namespace SuperEditor.Records;

/// <summary>One row of the list of records: a catalog, or a record under one.</summary>
/// <param name="Listed">The record, or null for the catalog's own row.</param>
/// <param name="Count">How many files the catalog has.</param>
public sealed record RecordRow(string Catalog, ListedRecord? Listed, int Count, bool Open);

/// <summary>
/// The project's records as the window shows them: every catalog with what's in it, which record is selected and what
/// its file holds, and whether the records show or the open scene does. The files are the only state of the records
/// themselves, so they're read again when they change on disk.
/// </summary>
public sealed class RecordSession
{
    /// <summary>Ids in the order people expect, with <c>axe-2</c> before <c>axe-10</c>.</summary>
    private static readonly StringComparer ById = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering);

    private readonly SceneSession _scene;
    private readonly ProjectFolder? _project;
    private readonly RecordFolder? _folder;
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
    private IReadOnlyList<(string Name, IReadOnlyList<ListedRecord> Records)> _catalogs = [];
    private int _sceneReveals;

    public RecordSession(SceneSession scene)
    {
        _scene = scene;
        _sceneReveals = scene.Reveals;
        if (scene.Folder is { } scenes)
        {
            _project = ProjectFolder.Of(scenes);
            _folder = new RecordFolder(_project);
        }
    }

    /// <summary>Whether a project is open, which can have records.</summary>
    public bool HasProject => _project is not null;

    /// <summary>Whether the window shows the records in place of the open scene's hierarchy and properties.</summary>
    public bool Showing { get; private set; }

    /// <summary>The rows of the list: each catalog in ordinal order, with its records by id under it unless it's folded.</summary>
    public IReadOnlyList<RecordRow> Rows { get; private set; } = [];

    /// <summary>The file of the selected record, such as <c>content/items/axe.json</c>, or null when none is.</summary>
    public string? Selected { get; private set; }

    /// <summary>What the selected record holds, or null when none is selected.</summary>
    public OpenRecord? Open { get; private set; }

    /// <summary>Rises each time the selected record is read.</summary>
    public int Revision { get; private set; }

    /// <summary>The selected record's file when it was selected other than by a click in the list, which then scrolls to it.</summary>
    public string? Revealed { get; private set; }

    /// <summary>Rises each time a record is revealed, so revealing the same one twice scrolls to it twice.</summary>
    public int Reveals { get; private set; }

    /// <summary>Shows the records, or the open scene.</summary>
    public void Show(bool records)
    {
        Showing = records;
        if (records)
        {
            Refresh();
            RefreshNames();
        }
    }

    /// <summary>Selects the record in a file, or nothing for null or a file that's no longer listed.</summary>
    public void Select(string? file, bool reveal = false)
    {
        Revealed = reveal ? file : null;
        if (reveal)
        {
            Reveals++;
        }

        if (file == Selected)
        {
            return;
        }

        var listed = file is null ? null : Listed(file);
        Selected = listed?.Record.File;
        Read(listed?.Record);
    }

    /// <summary>
    /// Shows the records with the one of this name selected, such as <c>items/axe</c>. With no such record, none is.
    /// </summary>
    public void Reveal(string name)
    {
        Show(true);
        var record = _catalogs.SelectMany(catalog => catalog.Records).FirstOrDefault(listed => listed.Record.Name == name)?.Record;
        if (record is not null && _collapsed.Remove(record.Catalog))
        {
            MakeRows();
        }

        Select(record?.File, reveal: true);
    }

    /// <summary>Shows a catalog's records in the list, or hides them when they show.</summary>
    public void Toggle(string catalog)
    {
        if (!_collapsed.Remove(catalog))
        {
            _collapsed.Add(catalog);
        }

        MakeRows();
    }

    /// <summary>
    /// Selects the record this many below the selected one in the list, or above it for a negative number, stopping at
    /// the ends. With nothing selected it's the first going down and the last going up.
    /// </summary>
    public void SelectRow(int step)
    {
        string[] files = [.. Rows.Select(row => row.Listed?.Record.File).OfType<string>()];
        if (files.Length > 0 && step != 0)
        {
            int at = Array.IndexOf(files, Selected);
            int to = at < 0 ? (step > 0 ? 0 : files.Length - 1) : Math.Clamp(at + step, 0, files.Length - 1);
            Select(files[to], reveal: true);
        }
    }

    /// <summary>
    /// Goes back to the scene when something in it was picked, such as in the scene view, so that what was picked shows.
    /// </summary>
    public void Follow()
    {
        if (_scene.Reveals != _sceneReveals)
        {
            _sceneReveals = _scene.Reveals;
            Show(false);
        }
    }

    /// <summary>Reads the selected record again when its file or its schema changed.</summary>
    public void Refresh()
    {
        if (Open is { } open && open.Changed())
        {
            Reload();
        }
    }

    /// <summary>
    /// Reads the selected record again whether it looks changed or not. After a command that has just written it, two
    /// writes close together can leave a file with the time and the length it had.
    /// </summary>
    public void Reload()
    {
        if (Open is { } open)
        {
            Read(open.Record);
        }
    }

    /// <summary>What a record's file has now, whether it's the selected one or not, or null when it can't be read.</summary>
    public JsonElement? Values(RecordFile record)
    {
        var holds = Open?.Record.File == record.File ? Open : new OpenRecord(_project!, record);
        return holds.Problem is null ? holds.Values : null;
    }

    /// <summary>Every name a field that names something can have: the ids in the catalogs it can name, or the project's models.</summary>
    public IReadOnlyList<string> Names(FieldSchema schema)
    {
        if (_folder is null)
        {
            return [];
        }

        try
        {
            return schema.IsModel
                ? _folder.Models()
                : [.. schema.To.SelectMany(_folder.Records).Where(listed => listed.Readable).Select(listed => listed.Record.Id).Distinct().Order(ById)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A folder that's gone has nothing to name.
            return [];
        }
    }

    /// <summary>Looks for records and catalogs that came, went or got another id. It only looks while they show.</summary>
    public void RefreshNames()
    {
        if (_folder is null || !Showing)
        {
            return;
        }

        List<(string Name, IReadOnlyList<ListedRecord> Records)> catalogs;
        try
        {
            catalogs = [.. _folder.Catalogs().Select(name => (name, Sorted(_folder.Records(name))))];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A folder went away while it was looked through. The next look finds what's there then.
            return;
        }

        if (catalogs.Count == _catalogs.Count && catalogs.Zip(_catalogs).All(pair => pair.First.Name == pair.Second.Name && pair.First.Records.SequenceEqual(pair.Second.Records)))
        {
            return;
        }

        _catalogs = catalogs;
        MakeRows();
        if (Selected is not null)
        {
            if (Listed(Selected) is not { } listed)
            {
                Select(null);
            }
            else if (listed.Record != Open?.Record)
            {
                Read(listed.Record);
            }
        }
    }

    private static IReadOnlyList<ListedRecord> Sorted(IReadOnlyList<ListedRecord> records) =>
        [.. records.OrderBy(listed => listed.Record.Id, ById).ThenBy(listed => listed.Record.File, StringComparer.Ordinal)];

    private ListedRecord? Listed(string file) =>
        _catalogs.SelectMany(catalog => catalog.Records).FirstOrDefault(listed => listed.Record.File == file);

    private void Read(RecordFile? record)
    {
        Open = record is null ? null : new OpenRecord(_project!, record, Open);
        Revision++;
    }

    private void MakeRows()
    {
        var rows = new List<RecordRow>();
        foreach (var (name, records) in _catalogs)
        {
            bool open = !_collapsed.Contains(name);
            rows.Add(new RecordRow(name, null, records.Count, open));
            if (open)
            {
                rows.AddRange(records.Select(listed => new RecordRow(name, listed, records.Count, open)));
            }
        }

        Rows = rows;
    }
}
