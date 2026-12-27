using System.Text.Json;
using SuperEditor.Browser;
using SuperEditor.Checking;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;

namespace SuperEditor.Records;

/// <summary>One row of the list of records: a catalog, or a record under one.</summary>
/// <param name="Listed">The record, or null for the catalog's own row.</param>
/// <param name="Count">How many files the catalog has.</param>
public sealed record RecordRow(string Catalog, ListedRecord? Listed, int Count, bool Open);

/// <summary>
/// The project's records as the window shows them: every catalog with what's in it, which record is selected and what
/// its file holds, and whether any of that is in sight. The files are the only state of the records
/// themselves, so they're read again when they change on disk. A form edits the selected record, or several as one: what
/// it knows as <see cref="Shown"/> is a <see cref="RecordFile"/> or a <see cref="RecordGroup"/>.
/// </summary>
/// <param name="check">What was found wrong with the records, or null for nothing.</param>
/// <param name="folder">What another session reads the same records through, so that no file is read twice.</param>
public sealed class RecordSession(SceneSession scene, ContentCheck? check = null, RecordFolder? folder = null) : IFormSubject
{
    private readonly HashSet<string> _collapsed = new(StringComparer.Ordinal);
    private IReadOnlyList<(string Name, IReadOnlyList<ListedRecord> Records)> _catalogs = [];

    /// <summary>The files of the selected records. The one that was clicked last is <see cref="Selected"/>.</summary>
    private HashSet<string> _picked = new(StringComparer.Ordinal);

    /// <summary>The catalog the table shows, unless it's gone or none was chosen.</summary>
    private string? _catalog;

    /// <summary>The schema of the catalog that shows, or null when none does.</summary>
    private SchemaFile? _schema;

    /// <summary>What several selected records have in common, and when that was worked out.</summary>
    private (int Revision, RecordGroup Group, CommonValues Values)? _common;

    /// <summary>The files of records that were asked for by a name in the selected ones, which an edit there can change too.</summary>
    private readonly HashSet<string> _referred = new(StringComparer.Ordinal);

    /// <summary>What the records are read through, or null when no project is open. The editor's commands read them through it too.</summary>
    public RecordFolder? Folder { get; } = folder ?? (scene.Folder is { } scenes ? new RecordFolder(ProjectFolder.Of(scenes)) : null);

    /// <summary>Whether a project is open, which can have records.</summary>
    public bool HasProject => Folder is not null;

    /// <summary>Whether the records are in sight, in their own panel or in the properties. They're only read again while they are.</summary>
    public bool Showing { get; private set; }

    /// <summary>The rows of the list: each catalog in ordinal order, with its records by id under it unless it's folded.</summary>
    public IReadOnlyList<RecordRow> Rows { get; private set; } = [];

    /// <summary>The file of the selected record, such as <c>content/items/axe.json</c>, or null when none is.</summary>
    public string? Selected => Open?.Record.File;

    /// <summary>The files of every selected record, all of one catalog. It's another set each time it changes.</summary>
    public IReadOnlySet<string> Picked => _picked;

    /// <summary>The selected records that can be read, in the order of their ids.</summary>
    public IReadOnlyList<RecordFile> Group { get; private set; } = [];

    /// <summary>The catalog that shows as a table: the one that was last clicked, or that the selected record is in.</summary>
    public string? Catalog => _catalogs.Any(catalog => catalog.Name == _catalog) ? _catalog : _catalogs.FirstOrDefault().Name;

    /// <summary>The records of <see cref="Catalog"/>, by id.</summary>
    public IReadOnlyList<ListedRecord> InCatalog => Catalog is { } catalog ? Of(catalog) : [];

    /// <summary>What the fields of the records in <see cref="Catalog"/> can be, or null when that can't be read.</summary>
    public FieldSchema? CatalogSchema => _schema?.Schema;

    /// <summary>Why there's no <see cref="CatalogSchema"/>, or null when there is.</summary>
    public string? CatalogProblem =>
        _schema is { Problem: { } problem, File: var file } ? $"{file} can't be read, so the fields of its records aren't known. {problem.Message}" : null;

    /// <summary>Rises each time a record of any catalog is another than it was, or the catalog that shows is.</summary>
    public int ListRevision { get; private set; }

    /// <summary>What the selected record holds, or null when none is selected. It's another one each time the record is read.</summary>
    public OpenRecord? Open { get; private set; }

    /// <summary>The selected record's file when it was selected other than by a click in the list, which then scrolls to it.</summary>
    public string? Revealed { get; private set; }

    /// <summary>Rises each time a record is revealed, so revealing the same one twice scrolls to it twice.</summary>
    public int Reveals { get; private set; }

    /// <summary>The files of the records that show in the list, from top to bottom.</summary>
    public string[] Files => [.. Rows.Select(row => row.Listed?.Record.File).OfType<string>()];

    public object? Shown => !Showing ? null
        : Group.Count > 1 ? new RecordGroup(Group) is var group && Common(group) is not null ? group : null
        : Open is { Problem: null } open ? open.Record : null;

    public string Kind => _schema?.File ?? "";

    public IEnumerable<(string Path, string Text, string? Fix)> Problems => check is not null && Group.Count < 2 && Open is { } open
        ? check.Of(open.Record.File).Where(problem => problem.Field is not null).Select(problem => (problem.Field!, problem.Text, problem.Fix))
        : [];

    public int References => ListRevision;

    private IEnumerable<ListedRecord> All => _catalogs.SelectMany(catalog => catalog.Records);

    /// <summary>Has the window show the records, as something in them asked to be seen.</summary>
    public Action? Asked { get; set; }

    /// <summary>Told when a record is selected here, or none is, by whoever does it. The properties and the keys follow.</summary>
    public Action<bool>? Chosen { get; set; }

    /// <summary>Says whether the records are in sight.</summary>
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

        if (file != Selected || _picked.Count > 1)
        {
            Pick(Listed(file), []);
        }

        Chosen?.Invoke(Selected is not null);
    }

    /// <summary>
    /// Adds a record to the selected ones, or takes it out when it's one of them. One of another catalog, or one that
    /// can't be read, is selected alone, as they have no fields in common.
    /// </summary>
    public void Pick(string file)
    {
        if (Listed(file) is not { Readable: true } listed || Listed(Selected) is not { Readable: true } now || listed.Record.Catalog != now.Record.Catalog)
        {
            Select(file);
        }
        else if (!_picked.Contains(file))
        {
            Pick(listed, _picked);
        }
        else
        {
            string[] left = [.. _picked.Where(picked => picked != file)];
            Pick(Selected == file ? Listed(left.LastOrDefault()) : now, left);
        }

        Chosen?.Invoke(Selected is not null);
    }

    /// <summary>Selects every record from the selected one to this one, in the order they show.</summary>
    /// <param name="shown">The files that show, in their order.</param>
    public void PickTo(string file, string[] shown)
    {
        int from = Array.IndexOf(shown, Selected);
        int to = Array.IndexOf(shown, file);
        if (from < 0 || to < 0 || Listed(Selected) is not { Readable: true })
        {
            Select(file);
            return;
        }

        PickAll(shown[Math.Min(from, to)..(Math.Max(from, to) + 1)]);
    }

    /// <summary>
    /// Selects all of these records that can be read. The one that was clicked last stays the one that a next click goes
    /// from when it's one of them.
    /// </summary>
    public void PickAll(string[] files)
    {
        if (files.OrderByDescending(file => file == Selected).Select(Listed).FirstOrDefault(listed => listed is { Readable: true }) is { } first)
        {
            Pick(first, files.Intersect(Of(first.Record.Catalog).Where(listed => listed.Readable).Select(listed => listed.Record.File)));
            Chosen?.Invoke(true);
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
        string catalog = group.Records[0].Catalog;
        var files = group.Records.Select(record => record.File).ToHashSet();
        JsonElement[] values = [.. Of(catalog).Where(listed => listed.HasValues && files.Contains(listed.Record.File)).Select(listed => listed.Values)];
        if (SchemaOf(catalog) is not { } schema || values.Length == 0)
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
        if (found is not [{ HasValues: true, Record: var record, Values: var values }] || SchemaOf(record.Catalog) is not { } schema)
        {
            return null;
        }

        _referred.Add(record.File);
        return new ReferredRecord(record, schema, values);
    }

    public int Users(ReferredRecord record) => _catalogs.Sum(catalog => SchemaOf(catalog.Name) is { } schema
        ? catalog.Records.Count(user => user.HasValues && RecordReferences.Names(user.Values, schema, record.Record))
        : 0);

    /// <summary>The records of a catalog, by id.</summary>
    public IReadOnlyList<ListedRecord> Of(string catalog) => _catalogs.FirstOrDefault(known => known.Name == catalog).Records ?? [];

    /// <summary>
    /// Shows a catalog as the table. One that shows already is folded in the list, or unfolded.
    /// </summary>
    public void Choose(string catalog)
    {
        if (catalog == Catalog)
        {
            _collapsed.SymmetricExceptWith([catalog]);
            MakeRows();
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
        Asked?.Invoke();
        Reveal(All.FirstOrDefault(listed => listed.Record.Name == name)?.Record);
    }

    /// <summary>The same for the record in a file, such as <c>content/items/axe.json</c>, which doesn't have to be readable.</summary>
    public void RevealFile(string file)
    {
        Show(true);
        Asked?.Invoke();
        Reveal(Listed(file)?.Record);
    }

    private void Reveal(RecordFile? record)
    {
        if (record is not null)
        {
            Unfold(record.Catalog);
        }

        Select(record?.File, reveal: true);
    }

    /// <summary>Reads the selected record and the schemas again when their files changed.</summary>
    public void Refresh()
    {
        RefreshSchema();
        if (Open?.Changed() == true)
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
            Folder?.Forget(file);
        }

        RefreshNames();
        if (Open is { } open)
        {
            Open = Folder!.Open(open.Record);
        }
    }

    /// <summary>Has the content checked again, as only that can tell whether nothing is wrong any more.</summary>
    public void Fixed() => check?.CheckAgain();

    public bool Mixed(object shown, string path) => shown is RecordGroup group && Common(group)?.Mixed.Contains(path) == true;

    public JsonElement? Value(object shown, string path) => At(shown is RecordGroup group ? Common(group)?.Values : Values((RecordFile)shown), path);

    /// <summary>What's at a path in a record's values, such as <c>healing.amount</c>, or null when nothing is.</summary>
    internal static JsonElement? At(JsonElement? values, string path) => path.Split('.')
        .Aggregate(values, (holder, name) => holder is { ValueKind: JsonValueKind.Object } known && known.TryGetProperty(name, out var inside) ? inside : null);

    public string Command(object shown, string path, string? json) => RecordValue.Command(shown is RecordGroup group ? group.Records : [(RecordFile)shown], path, json);

    /// <summary>Every name a field that names something can have: the ids in the catalogs it can name, the scenes, or the project's files of a kind.</summary>
    public IReadOnlyList<string> Names(FieldSchema schema) =>
        schema.Kind == FieldSchema.SceneKind ? scene.Names : Look(folder => folder.Names(schema)) ?? [];

    /// <summary>A model, a texture or a sound is called by its path in the content folder, and a record by the id in its file.</summary>
    public string? NameOf(FieldSchema schema, CarriedFile file)
    {
        if (schema.FileKind != file.Kind)
        {
            return null;
        }

        string name = ContentFolder.InProject(file.Path);
        return file.Kind == FileKind.Record
            ? schema.To.SelectMany(Of).FirstOrDefault(listed => listed.Readable && listed.Record.File == name)?.Record.Id
            : file.Path;
    }

    /// <summary>Looks for records and catalogs that came, went or got another id. It only looks while they show.</summary>
    public void RefreshNames()
    {
        if (!Showing
            || Look(folder => folder.Catalogs().Select(name => (Name: name, Records: Sorted(folder.Records(name)))).ToList()) is not { } catalogs
            || (catalogs.Select(catalog => catalog.Name).SequenceEqual(_catalogs.Select(catalog => catalog.Name)) && catalogs.SelectMany(catalog => catalog.Records).SequenceEqual(All)))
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
        string[] left = [.. _picked.Where(file => Listed(file) is { } known && (known.Readable || _picked.Count == 1))];
        if (Listed(Selected) is not { } listed)
        {
            // A record that was put in another folder has another file, and stays selected.
            var moved = All.FirstOrDefault(known => known.Readable && known.Record.Name == Open?.Record.Name);
            Pick(moved ?? Listed(left.FirstOrDefault()), left);
            return;
        }

        SetPicked(left.Append(Selected));
        if (listed.Record != Open?.Record)
        {
            Open = Folder!.Open(listed.Record);
        }
    }

    /// <summary>What's found in the project's folders, or null when one goes away meanwhile. The next look finds what's there then.</summary>
    private T? Look<T>(Func<RecordFolder, T> find)
        where T : class
    {
        T? found = null;
        TextFiles.Try(() => found = Folder is null ? null : find(Folder));
        return found;
    }

    /// <summary>Selects a record, along with these others, or nothing for null.</summary>
    private void Pick(ListedRecord? listed, IEnumerable<string> others)
    {
        _referred.Clear();
        SetPicked(listed is null ? [] : others.Append(listed.Record.File));
        Open = null;
        if (listed is not null)
        {
            ShowCatalog(listed.Record.Catalog);
            Open = Folder!.Open(listed.Record);
        }
    }

    private void SetPicked(IEnumerable<string> files)
    {
        // What was given may be made from the set itself.
        _picked = files.ToHashSet(StringComparer.Ordinal);
        Group = [.. All.Where(listed => listed.Readable && _picked.Contains(listed.Record.File)).Select(listed => listed.Record)];
    }

    private void ShowCatalog(string catalog)
    {
        bool another = catalog != Catalog;
        _catalog = catalog;
        if (another)
        {
            ListRevision++;
            RefreshSchema();
        }
    }

    /// <summary>Reads the schema of the catalog that shows when it's another one or its file changed.</summary>
    private void RefreshSchema()
    {
        var read = Catalog is { } catalog ? Folder!.Schema(catalog) : null;
        if (read != _schema)
        {
            _schema = read;
            ListRevision++;
        }
    }

    /// <summary>What a record's file has now, whether it's the selected one or not, or null when it can't be read.</summary>
    private JsonElement? Values(RecordFile record)
    {
        var holds = Open?.Record.File == record.File ? Open : Folder!.Open(record);
        return holds.Problem is null ? holds.Values : null;
    }

    private FieldSchema? SchemaOf(string catalog) => catalog == Catalog ? CatalogSchema : Folder!.Schema(catalog).Schema;

    private static IReadOnlyList<ListedRecord> Sorted(IReadOnlyList<ListedRecord> records) =>
        [.. records.OrderBy(listed => listed.Record.Id, HierarchyRows.ByName).ThenBy(listed => listed.Record.File, StringComparer.Ordinal)];

    private ListedRecord? Listed(string? file) => All.FirstOrDefault(listed => listed.Record.File == file);

    private void MakeRows() => Rows =
    [
        .. _catalogs.SelectMany(catalog =>
        {
            bool open = !_collapsed.Contains(catalog.Name);
            var records = open ? catalog.Records : [];

            // The catalog's own row comes first and has no record.
            return records.Prepend<ListedRecord?>(null).Select(listed => new RecordRow(catalog.Name, listed, catalog.Records.Count, open));
        }),
    ];
}
