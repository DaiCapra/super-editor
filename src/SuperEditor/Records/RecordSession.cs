using System.Globalization;
using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Forms;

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
    internal static readonly StringComparer ById = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering);

    private readonly SceneSession _scene;
    private readonly ProjectFolder? _project;
    private readonly RecordFolder? _folder;
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
    private IReadOnlyList<(string Name, IReadOnlyList<ListedRecord> Records)> _catalogs = [];
    private int _sceneReveals;

    /// <summary>The files of the selected records. The one that was clicked last is <see cref="Selected"/>.</summary>
    private HashSet<string> _picked = new(StringComparer.Ordinal);

    /// <summary>The catalog the table shows, unless it's gone or none was chosen.</summary>
    private string? _catalog;

    /// <summary>What the table's schema file had when it was last read, and which catalog's it is.</summary>
    private (string? Catalog, FileStamp Stamp) _schemaRead;

    /// <summary>What several selected records have in common, and when that was worked out.</summary>
    private (int Revision, RecordGroup Group, CommonValues Values)? _common;

    /// <summary>The files of records that were asked for by a name in the selected ones, which an edit there can change too.</summary>
    private readonly HashSet<string> _referred = new(StringComparer.Ordinal);

    /// <summary>The schemas that were read for records of catalogs other than the one that shows.</summary>
    private readonly Dictionary<string, (FileStamp Stamp, FieldSchema? Schema)> _schemas = new(StringComparer.Ordinal);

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

    /// <summary>The files of every selected record, all of one catalog. It's another set each time it changes.</summary>
    public IReadOnlySet<string> Picked => _picked;

    /// <summary>The selected records that can be read, in the order of their ids.</summary>
    public IReadOnlyList<RecordFile> Group { get; private set; } = [];

    /// <summary>The catalog that shows as a table: the one that was last clicked, or that the selected record is in.</summary>
    public string? Catalog => _catalogs.Any(catalog => catalog.Name == _catalog) ? _catalog : _catalogs.FirstOrDefault().Name;

    /// <summary>The records of <see cref="Catalog"/>, by id.</summary>
    public IReadOnlyList<ListedRecord> InCatalog => Catalog is { } catalog ? Of(catalog) : [];

    /// <summary>What the fields of the records in <see cref="Catalog"/> can be, or null when that can't be read.</summary>
    public FieldSchema? CatalogSchema { get; private set; }

    /// <summary>Why there's no <see cref="CatalogSchema"/>, or null when there is.</summary>
    public string? CatalogProblem { get; private set; }

    /// <summary>Rises each time a record of any catalog is another than it was, or the catalog that shows is.</summary>
    public int ListRevision { get; private set; }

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

        if (file == Selected && _picked.Count <= 1)
        {
            return;
        }

        Pick(file is null ? null : Listed(file), []);
    }

    /// <summary>
    /// Adds a record to the selected ones, or takes it out when it's one of them. One of another catalog, or one that
    /// can't be read, is selected alone, as they have no fields in common.
    /// </summary>
    public void Pick(string file)
    {
        if (Listed(file) is not { } listed || Selected is not { } selected || Listed(selected) is not { Readable: true } now
            || !listed.Readable || listed.Record.Catalog != now.Record.Catalog)
        {
            Select(file);
            return;
        }

        if (!_picked.Contains(file))
        {
            Pick(listed, _picked);
            return;
        }

        string[] left = [.. _picked.Where(picked => picked != file)];
        Pick(left.Length == 0 ? null : Listed(selected == file ? left[^1] : selected), left);
    }

    /// <summary>Selects every record from the selected one to this one, in the order they show.</summary>
    /// <param name="shown">The files that show, in their order.</param>
    public void PickTo(string file, IReadOnlyList<string> shown)
    {
        int from = Selected is null ? -1 : shown.ToList().IndexOf(Selected);
        int to = shown.ToList().IndexOf(file);
        if (from < 0 || to < 0 || Listed(shown[from]) is not { Readable: true } first)
        {
            Select(file);
            return;
        }

        // The one it began at stays the one that a next click goes from.
        PickAll(shown.Skip(Math.Min(from, to)).Take(Math.Abs(to - from) + 1), first);
    }

    /// <summary>Selects all of these records that can be read.</summary>
    public void PickAll(IReadOnlyList<string> files)
    {
        var first = (Selected is not null && files.Contains(Selected) ? Listed(Selected) : null) is { Readable: true } selected
            ? selected
            : files.Select(Listed).FirstOrDefault(listed => listed is { Readable: true });
        if (first is not null)
        {
            PickAll(files, first);
        }
    }

    /// <summary>What several records have in common, for a form that shows them as one. Null when their fields aren't known.</summary>
    public CommonValues? Common(RecordGroup group)
    {
        if (_common is { } known && known.Revision == ListRevision && known.Group.Equals(group))
        {
            return known.Values;
        }

        // They may be of a catalog that no longer shows, as an edit is finished after something else is selected.
        var schema = group.Records[0].Catalog == Catalog ? CatalogSchema : ReadSchema(group.Records[0].SchemaFile).Schema;
        var records = Of(group.Records[0].Catalog)
            .Where(listed => listed.Values.ValueKind == JsonValueKind.Object)
            .ToDictionary(listed => listed.Record.File, listed => listed.Values);
        JsonElement[] values = [.. group.Records.Where(record => records.ContainsKey(record.File)).Select(record => records[record.File])];
        if (schema is null || values.Length == 0)
        {
            return null;
        }

        var common = CommonValues.Of(schema, values);
        _common = (ListRevision, group, common);
        return common;
    }

    /// <summary>The record that a reference with this id names, or null when there's none, several, or one that can't be read.</summary>
    public ReferredRecord? Referred(FieldSchema reference, string id)
    {
        var found = reference.To.SelectMany(Of).Where(listed => listed.Readable && listed.Record.Id == id).Take(2).ToList();
        if (found is not [{ Values.ValueKind: JsonValueKind.Object, Record: var record, Values: var values }] || SchemaFor(record) is not { } schema)
        {
            return null;
        }

        _referred.Add(record.File);
        return new ReferredRecord(record, schema, values);
    }

    /// <summary>How many of the project's records name this one.</summary>
    public int Users(RecordFile record) => _catalogs
        .SelectMany(catalog => catalog.Records)
        .Count(user => user.Values.ValueKind == JsonValueKind.Object
            && SchemaFor(user.Record) is { } schema
            && RecordReferences.Names(user.Values, schema, record));

    /// <summary>The records of a catalog, by id.</summary>
    public IReadOnlyList<ListedRecord> Of(string catalog) => _catalogs.FirstOrDefault(known => known.Name == catalog).Records ?? [];

    /// <summary>
    /// Shows a catalog as the table. One that shows already is folded in the list, or unfolded.
    /// </summary>
    public void Choose(string catalog)
    {
        if (catalog == Catalog)
        {
            Toggle(catalog);
            return;
        }

        Select(null);
        ShowCatalog(catalog);
        Unfold(catalog);
    }

    /// <summary>Has the list show a catalog's records.</summary>
    public void Unfold(string catalog)
    {
        if (_collapsed.Remove(catalog))
        {
            MakeRows();
        }
    }

    /// <summary>
    /// Shows the records with the one of this name selected, such as <c>items/axe</c>. With no such record, none is.
    /// </summary>
    public void Reveal(string name)
    {
        Show(true);
        var record = _catalogs.SelectMany(catalog => catalog.Records).FirstOrDefault(listed => listed.Record.Name == name)?.Record;
        if (record is not null)
        {
            Unfold(record.Catalog);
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
        SelectRow(step, [.. Rows.Select(row => row.Listed?.Record.File).OfType<string>()]);
    }

    /// <summary>The same through these files, as the table can have them in another order than the list.</summary>
    public void SelectRow(int step, string[] files)
    {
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

    /// <summary>Reads the selected record and the schemas again when their files changed.</summary>
    public void Refresh()
    {
        RefreshSchema();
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
        foreach (string file in _picked.Concat(_referred))
        {
            _folder?.Forget(file);
        }

        RefreshNames();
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
        ListRevision++;
        MakeRows();
        RefreshSchema();
        if (Selected is null)
        {
            return;
        }

        // The ones that are gone, or can't be read any more, are no longer among several.
        var left = _picked.Count == 1 ? _picked.Where(file => Listed(file) is not null).ToList() : [.. _picked.Where(file => Listed(file) is { Readable: true })];
        if (Listed(Selected) is not { } listed)
        {
            Pick(left.Count == 0 ? null : Listed(left[0]), left);
        }
        else
        {
            SetPicked(left.Append(Selected));
            if (listed.Record != Open?.Record)
            {
                Read(listed.Record);
            }
        }
    }

    private void PickAll(IEnumerable<string> files, ListedRecord first)
    {
        var catalog = Of(first.Record.Catalog).Where(listed => listed.Readable).Select(listed => listed.Record.File).ToHashSet(StringComparer.Ordinal);
        Pick(first, files.Where(catalog.Contains));
    }

    /// <summary>Selects a record, along with these others, or nothing for null.</summary>
    private void Pick(ListedRecord? listed, IEnumerable<string> others)
    {
        _referred.Clear();
        Selected = listed?.Record.File;
        SetPicked(listed is null ? [] : others.Append(listed.Record.File));
        if (listed is not null)
        {
            ShowCatalog(listed.Record.Catalog);
        }

        Read(listed?.Record);
    }

    private void SetPicked(IEnumerable<string> files)
    {
        // What was given may be made from the set itself.
        _picked = files.ToHashSet(StringComparer.Ordinal);
        Group = _picked.Count == 0 ? [] :
        [
            .. _catalogs.SelectMany(catalog => catalog.Records)
                .Where(listed => listed.Readable && _picked.Contains(listed.Record.File))
                .Select(listed => listed.Record),
        ];
    }

    private void ShowCatalog(string catalog)
    {
        if (catalog != Catalog)
        {
            _catalog = catalog;
            ListRevision++;
            RefreshSchema();
        }

        _catalog = catalog;
    }

    /// <summary>Reads the schema of the catalog that shows when it's another one or its file changed.</summary>
    private void RefreshSchema()
    {
        if (Catalog is not { } catalog || _project is null)
        {
            (CatalogSchema, CatalogProblem, _schemaRead) = (null, null, default);
            return;
        }

        // The stamp is taken first, so a change during the read shows as a newer stamp and is read again.
        string file = RecordFolder.SchemaOf(catalog);
        var read = (catalog, FileStamp.Of(_project.FileOf(file)));
        if (_schemaRead != read)
        {
            (CatalogSchema, CatalogProblem) = ReadSchema(file);
            _schemaRead = read;
            ListRevision++;
        }
    }

    /// <summary>The schema of a record of any catalog, which is the same object until its file changes.</summary>
    private FieldSchema? SchemaFor(RecordFile record)
    {
        if (record.Catalog == Catalog)
        {
            return CatalogSchema;
        }

        var stamp = FileStamp.Of(_project!.FileOf(record.SchemaFile));
        if (!_schemas.TryGetValue(record.SchemaFile, out var known) || known.Stamp != stamp)
        {
            known = (stamp, ReadSchema(record.SchemaFile).Schema);
            _schemas[record.SchemaFile] = known;
        }

        return known.Schema;
    }

    private (FieldSchema? Schema, string? Problem) ReadSchema(string file)
    {
        try
        {
            return (FieldSchema.Read(TextFiles.Read(_project!.FileOf(file))), null);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return (null, $"{file} can't be read, so the fields of its records aren't known. {e.Message}");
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
