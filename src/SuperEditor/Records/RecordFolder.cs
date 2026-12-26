using System.Text.Json;
using SuperEditor.Browser;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Hierarchy;

namespace SuperEditor.Records;

/// <summary>
/// Finds the records a project keeps under its <c>content</c> folder. A catalog is a folder there that the engine wrote
/// a schema for, and every JSON file in it, at any depth, is one record, which is called what its <c>id</c> says.
/// </summary>
/// <remarks>
/// The folders are looked through again each time, since a game, a text editor or a command can change them in between.
/// Only a file that has changed since this read it is read again, so a big catalog can be listed often.
/// </remarks>
public sealed class RecordFolder(ProjectFolder project)
{
    internal const string ContentFolder = "content";
    internal const string SchemasFolder = ContentFolder + "/.schemas";

    /// <summary>The files the engine cooks a model from.</summary>
    internal static readonly string[] ModelExtensions = [".glb", ".gltf", ".fbx", ".obj"];

    /// <summary>How many changed files are still read one after the other, as threads cost more than that saves.</summary>
    private const int FewFiles = 16;

    private const string Naming = "A record is named by its catalog and its id, such as items/axe.";

    /// <summary>What each file had when it was last read, by the file's full path.</summary>
    private readonly Dictionary<string, Known> _known = new(StringComparer.Ordinal);

    private readonly SchemaFiles _schemas = new(project);

    /// <summary>The name of every folder that has a schema, in ordinal order.</summary>
    public IReadOnlyList<string> Catalogs() => WithSchema(Folders());

    /// <summary>
    /// The record with this name, such as <c>items/axe</c>. One that isn't there is refused. The name is only compared
    /// with the folders and ids that are there and never made into a path, so it can't lead out of the content folder.
    /// </summary>
    public RecordFile Find(string name)
    {
        var catalogs = CatalogsFor(name);
        foreach (string catalog in catalogs)
        {
            switch (Records(catalog).Where(listed => listed.Readable && listed.Record.Name == name).Select(listed => listed.Record).ToList())
            {
                case [var found]:
                    return found;
                case [var one, var other, ..]:
                    throw new CommandRefused($"{one.File} and {other.File} both have the id {one.Id}, so it isn't clear which is meant. Change one of them by hand first.");
            }
        }

        throw NoRecord(name, catalogs);
    }

    /// <summary>The records with these names, in the same order. Any that isn't there is refused.</summary>
    public IReadOnlyList<RecordFile> FindAll(IReadOnlyList<string> names)
    {
        if (names.Count == 1)
        {
            return [Find(names[0])];
        }

        // Each catalog is looked through once. A name that isn't in there once is for Find to say something about.
        var known = Catalogs()
            .SelectMany(Records)
            .Where(listed => listed.Readable)
            .GroupBy(listed => listed.Record.Name, StringComparer.Ordinal)
            .Where(same => same.Count() == 1)
            .ToDictionary(same => same.Key, same => same.First().Record, StringComparer.Ordinal);
        return [.. names.Select(name => known.TryGetValue(name, out var record) ? record : Find(name))];
    }

    /// <summary>The record of this name when it isn't there yet, in a file called after its id.</summary>
    public RecordFile Place(string name)
    {
        string catalog = CatalogsFor(name)[0];
        string id = name[(catalog.Length + 1)..];
        return new RecordFile(catalog, id, $"{ContentFolder}/{catalog}/{id}.json", SchemaOf(catalog));
    }

    /// <summary>What a catalog's schema says now, or the problem there is with it.</summary>
    /// <param name="retry">Whether to read one again that couldn't be read, as something else may have had it open.</param>
    internal SchemaFile Schema(string catalog, bool retry = false) => _schemas.Of(SchemaOf(catalog), retry);

    /// <summary>What a record's file and its schema hold now.</summary>
    internal OpenRecord Open(RecordFile record) => new(project, record, _schemas.Of(record.SchemaFile, retry: true));

    /// <summary>Has a file read again whether it looks changed or not, as two writes close together can leave it looking the same.</summary>
    public void Forget(string file) => _known.Remove(project.FileOf(file));

    /// <summary>
    /// Every file in a catalog, in the order of the files' names. One that can't be read as a record is there too, called
    /// what its file is.
    /// </summary>
    public IReadOnlyList<ListedRecord> Records(string catalog)
    {
        string name = $"{ContentFolder}/{catalog}";
        string root = project.FileOf(name);
        string schema = SchemaOf(catalog);

        // A folder gives its files with their stamps, which is much quicker than asking for each.
        var files = FoldersFrom(root)
            .SelectMany(folder => new DirectoryInfo(folder).EnumerateFiles())
            .Where(file => IsRecord(file.Name))
            .OrderBy(file => file.FullName, StringComparer.Ordinal)
            .ToArray();
        ReadTogether(files);
        return
        [
            .. files.Select(file =>
            {
                var known = Read(file);
                var record = new RecordFile(catalog, known.Id ?? file.Name, name + file.FullName[root.Length..].Replace(Path.DirectorySeparatorChar, '/'), schema);
                return new ListedRecord(record, known.Id is not null, known.Values);
            }),
        ];
    }

    /// <summary>
    /// Every name that a field with this schema can have, as far as the content folder says: the ids of records, or the
    /// models, textures or sounds. The engine calls those by their paths from there with the extension, such as
    /// <c>props/log.glb</c>.
    /// </summary>
    public IReadOnlyList<string> Names(FieldSchema schema) => schema.FileKind switch
    {
        null => [],
        FileKind.Record => [.. schema.To.SelectMany(Records).Where(listed => listed.Readable).Select(listed => listed.Record.Id).Distinct().Order(HierarchyRows.ByName)],
        { } kind => Files(kind),
    };

    private IReadOnlyList<string> Files(FileKind kind) =>
    [
        .. FoldersInContent()
            .SelectMany(Directory.EnumerateFiles)
            .Where(file => !Path.GetFileName(file).StartsWith('.') && Browser.ContentFolder.KindOf(file) == kind)
            .Select(NameInContent)
            .Order(StringComparer.OrdinalIgnoreCase),
    ];

    /// <summary>The catalogs that can have a record of this name, the longest first. With none, the name is refused.</summary>
    private IReadOnlyList<string> CatalogsFor(string name)
    {
        var folders = Folders();
        var catalogs = WithSchema(folders);
        if (Holding(catalogs, name) is { Count: > 0 } holders)
        {
            return holders;
        }

        if (Holding(folders, name) is [var folder, ..])
        {
            throw new CommandRefused($"There's no schema for {folder} yet. Run the game from its source once, which writes one to {SchemasFolder}.");
        }

        string? there = catalogs.Count == 0 ? null : $"The project has {Wording.Sorted(catalogs)}.";
        int slash = name.IndexOf('/');
        throw new CommandRefused(slash <= 0 || slash == name.Length - 1
            ? $"{CommandArguments.Written(name)} doesn't name a record. {Naming} {there ?? "The project has no catalogs yet."}"
            : $"There's no catalog {name[..slash]}. {there ?? $"The project has none yet. {Naming}"}");
    }

    /// <summary>Says that none of these catalogs has a record, what the first has, and which file may be the one.</summary>
    private CommandRefused NoRecord(string name, IReadOnlyList<string> catalogs)
    {
        string[] ids = [.. Records(catalogs[0]).Where(listed => listed.Readable).Select(listed => listed.Record.Id).Distinct()];
        string? unread = catalogs.SelectMany(Records).FirstOrDefault(listed => !listed.Readable)?.Record.File;
        string there = ids.Length > 0 ? $" It has {Wording.Sorted(ids)}." : unread is null ? " It has no records yet." : "";
        string unknown = unread is null ? "" : $" {unread} couldn't be read, so its id isn't known.";
        return new CommandRefused($"{catalogs[0]} has no {name[(catalogs[0].Length + 1)..]}.{there}{unknown}");
    }

    /// <summary>The folders a name can be in, the longest first: it starts with the folder and a slash, and has an id after that.</summary>
    private static IReadOnlyList<string> Holding(IReadOnlyList<string> folders, string name) =>
        [.. folders.Where(folder => name.Length > folder.Length + 1 && name.StartsWith(folder + "/", StringComparison.Ordinal)).OrderByDescending(folder => folder.Length)];

    /// <summary>
    /// The folders that have a schema. A schema's name has a dash for each slash and can't be turned back for certain,
    /// so it's the folders' names that are turned into schemas'. The names are compared here and not by the system,
    /// which on Windows takes <c>Items</c> for <c>items</c>.
    /// </summary>
    private IReadOnlyList<string> WithSchema(IReadOnlyList<string> folders)
    {
        string schemas = project.FileOf(SchemasFolder);
        if (!Directory.Exists(schemas))
        {
            return [];
        }

        var written = Directory.EnumerateFiles(schemas).Select(project.NameOf).ToHashSet(StringComparer.Ordinal);
        return [.. folders.Where(folder => written.Contains(SchemaOf(folder)))];
    }

    /// <summary>The file with the schema of a catalog.</summary>
    private static string SchemaOf(string catalog) => $"{SchemasFolder}/{catalog.Replace('/', '-')}.schema.json";

    /// <summary>Every folder that could be a catalog, by its path from the content folder, in ordinal order.</summary>
    private IReadOnlyList<string> Folders() =>
    [
        .. FoldersInContent()
            .Skip(1)
            .Select(NameInContent)
            .Where(folder => folder != "scenes" && !folder.StartsWith("scenes/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>The content folder and all the ones in it, or none when the project has no content yet.</summary>
    private IEnumerable<string> FoldersInContent() => project.FileOf(ContentFolder) is var content && Directory.Exists(content) ? FoldersFrom(content) : [];

    private string NameInContent(string path) => project.NameOf(path)[(ContentFolder.Length + 1)..];

    /// <summary>What a file has, with no id when it can't be read or has none at its top. It's read only when it changed since it last was.</summary>
    private Known Read(FileInfo file)
    {
        // The stamp is taken first, so a change during the read shows as a newer stamp and is read again.
        var stamp = new FileStamp(file.LastWriteTimeUtc, file.Length);
        if (_known.TryGetValue(file.FullName, out var known) && known.Stamp == stamp)
        {
            return known;
        }

        return _known[file.FullName] = Load(file, stamp);
    }

    /// <summary>
    /// Reads the files that changed since they were last read on several threads at once, when there are many, such as
    /// the first time a big catalog is listed. <see cref="Read"/> then finds each as it was just read.
    /// </summary>
    private void ReadTogether(FileInfo[] files)
    {
        var changed = files
            .Select(file => (File: file, Stamp: new FileStamp(file.LastWriteTimeUtc, file.Length)))
            .Where(file => !_known.TryGetValue(file.File.FullName, out var known) || known.Stamp != file.Stamp)
            .ToArray();
        if (changed.Length < FewFiles)
        {
            return;
        }

        var read = new Known[changed.Length];
        Parallel.For(0, changed.Length, i => read[i] = Load(changed[i].File, changed[i].Stamp));
        for (int i = 0; i < changed.Length; i++)
        {
            _known[changed[i].File.FullName] = read[i];
        }
    }

    /// <summary>Reads a file, whatever was known of it. It touches nothing shared, so it can run beside others.</summary>
    private static Known Load(FileInfo file, FileStamp stamp)
    {
        string? id = null;
        JsonElement values = default;
        try
        {
            if (JsonFiles.Parse(TextFiles.Read(file.FullName)) is { ValueKind: JsonValueKind.Object } record
                && record.TryGetProperty("id", out var found)
                && found.ValueKind == JsonValueKind.String
                && found.GetString() is { Length: > 0 } text)
            {
                id = text;
                JsonValues.ReadTexts(record);
                values = record;
            }
        }
        catch (Exception e) when (TextFiles.IsFailure(e))
        {
            // Something else may have had it open, so it's read again the next time.
            stamp = FileStamp.Unread;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Text with an escape in it that spells none, such as "\ud800", is an InvalidOperationException. A record
            // with one still has its id.
        }

        return new Known(stamp, id, values);
    }

    /// <summary>
    /// Whether the engine takes a file for a record. It skips one whose name starts with a dot, and the settings for how
    /// content is cooked, which are in a <c>cook.json</c> or beside a file, such as in <c>axe.glb.cook.json</c>.
    /// </summary>
    internal static bool IsRecord(string name) =>
        name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        && !name.StartsWith('.')
        && name != "cook.json"
        && !name.EndsWith(".cook.json", StringComparison.Ordinal);

    private sealed record Known(FileStamp Stamp, string? Id, JsonElement Values);

    /// <summary>A folder and all the ones under it, but for those whose names start with a dot, which the engine skips too.</summary>
    internal static IEnumerable<string> FoldersFrom(string folder) => Directory.EnumerateDirectories(folder)
        .Where(inside => !Path.GetFileName(inside).StartsWith('.'))
        .SelectMany(FoldersFrom)
        .Prepend(folder);
}
