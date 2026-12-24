using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;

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
    private const string ContentFolder = "content";
    private const string SchemasFolder = ContentFolder + "/.schemas";
    private const string SchemaExtension = ".schema.json";
    private const string ScenesFolder = "scenes";

    /// <summary>The files the engine cooks a model from.</summary>
    private static readonly string[] ModelExtensions = [".glb", ".gltf", ".fbx", ".obj"];

    private const string Naming = "A record is named by its catalog and its id, such as items/axe.";

    /// <summary>What each file had when it was last read, by the file's full path.</summary>
    private readonly Dictionary<string, Known> _known = new(StringComparer.Ordinal);

    /// <summary>How many times a file was read.</summary>
    private int _readings;

    /// <summary>The name of every folder that has a schema, in ordinal order.</summary>
    public IReadOnlyList<string> Catalogs() => WithSchema(Folders());

    /// <summary>
    /// The record with this name, such as <c>items/axe</c>. One that isn't there is refused. The name is only compared
    /// with the folders and ids that are there and never made into a path, so it can't lead out of the content folder.
    /// </summary>
    public RecordFile Find(string name)
    {
        var folders = Folders();
        var catalogs = WithSchema(folders);
        var holders = Holding(catalogs, name);
        if (holders.Count == 0)
        {
            throw NoCatalog(name, folders, catalogs);
        }

        string? unread = null;
        IReadOnlyList<string> nearest = [];
        foreach (string catalog in holders)
        {
            string id = name[(catalog.Length + 1)..];
            var (files, firstUnread) = Read(catalog);
            var found = files.Where(file => file.Id == id).Select(file => file.File).ToList();
            if (found.Count > 1)
            {
                throw new CommandRefused($"{found[0]} and {found[1]} both have the id {id}, so it isn't clear which is meant. Change one of them by hand first.");
            }

            if (found.Count == 1)
            {
                return new RecordFile(catalog, id, found[0], SchemaOf(catalog));
            }

            unread ??= firstUnread;
            if (catalog == holders[0])
            {
                nearest = [.. files.Select(file => file.Id).Distinct()];
            }
        }

        throw NoRecord(holders[0], name[(holders[0].Length + 1)..], nearest, unread);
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

    /// <summary>The catalog and the id in the name of a record that isn't there yet, and the catalog's schema.</summary>
    public (string Catalog, string Id, string SchemaFile) Place(string name)
    {
        var folders = Folders();
        var catalogs = WithSchema(folders);
        return Holding(catalogs, name) is [var catalog, ..]
            ? (catalog, name[(catalog.Length + 1)..], SchemaOf(catalog))
            : throw NoCatalog(name, folders, catalogs);
    }

    /// <summary>Has a file read again whether it looks changed or not, as two writes close together can leave it looking the same.</summary>
    public void Forget(string file) => _known.Remove(project.FileOf(file));

    /// <summary>
    /// Every file in a catalog, in the order of the files' names. One that can't be read as a record is there too, called
    /// what its file is.
    /// </summary>
    public IReadOnlyList<ListedRecord> Records(string catalog) =>
        [.. Files(catalog).Select(file => new ListedRecord(
            new RecordFile(catalog, file.Id ?? Path.GetFileName(file.File), file.File, SchemaOf(catalog)), file.Id is not null, file.Values, file.Reading))];

    /// <summary>
    /// Every model in the content folder by the name the engine has for it, which is its path from there with the
    /// extension, such as <c>props/log.glb</c>.
    /// </summary>
    public IReadOnlyList<string> Models()
    {
        string content = project.FileOf(ContentFolder);
        return !Directory.Exists(content) ? [] :
        [
            .. FoldersUnder(content).Prepend(content)
                .SelectMany(Directory.EnumerateFiles)
                .Where(file => !Path.GetFileName(file).StartsWith('.') && ModelExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                .Select(file => project.NameOf(file)[(ContentFolder.Length + 1)..])
                .Order(StringComparer.OrdinalIgnoreCase),
        ];
    }

    private static CommandRefused NoRecord(string catalog, string id, IReadOnlyList<string> ids, string? unread)
    {
        string why = $"{catalog} has no {id}.";
        if (ids.Count > 0)
        {
            why += $" It has {Wording.Sorted(ids)}.";
        }
        else if (unread is null)
        {
            why += " It has no records yet.";
        }

        return new CommandRefused(unread is null ? why : $"{why} {unread} couldn't be read, so its id isn't known.");
    }

    private static CommandRefused NoCatalog(string name, IReadOnlyList<string> folders, IReadOnlyList<string> catalogs)
    {
        if (Holding(folders, name) is [var folder, ..])
        {
            return new CommandRefused($"There's no schema for {folder} yet. Run the game from its source once, which writes one to {SchemasFolder}.");
        }

        string there = catalogs.Count == 0 ? "The project has none yet." : $"The project has {Wording.Sorted(catalogs)}.";
        int slash = name.IndexOf('/');
        if (slash <= 0 || slash == name.Length - 1)
        {
            string known = catalogs.Count == 0 ? "The project has no catalogs yet." : there;
            return new CommandRefused($"{CommandArguments.Written(name)} doesn't name a record. {Naming} {known}");
        }

        return new CommandRefused($"There's no catalog {name[..slash]}. {there}{(catalogs.Count == 0 ? $" {Naming}" : "")}");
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
    internal static string SchemaOf(string catalog) => $"{SchemasFolder}/{catalog.Replace('/', '-')}{SchemaExtension}";

    /// <summary>Every folder that could be a catalog, by its path from the content folder, in ordinal order.</summary>
    private IReadOnlyList<string> Folders()
    {
        string content = project.FileOf(ContentFolder);
        if (!Directory.Exists(content))
        {
            return [];
        }

        string scenes = Path.Combine(content, ScenesFolder);
        return [.. FoldersIn(content)
            .Where(folder => folder != scenes)
            .SelectMany(folder => FoldersUnder(folder).Prepend(folder))
            .Select(folder => project.NameOf(folder)[(ContentFolder.Length + 1)..])
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>The records in a catalog, in the order of their files' names, and the first file that isn't one, if any.</summary>
    private (IReadOnlyList<(string Id, string File)> Files, string? Unread) Read(string catalog)
    {
        var files = new List<(string Id, string File)>();
        string? unread = null;
        foreach (var (id, file, _, _) in Files(catalog))
        {
            if (id is null)
            {
                unread ??= file;
            }
            else
            {
                files.Add((id, file));
            }
        }

        return (files, unread);
    }

    /// <summary>Each file in a catalog with its id, which is null when it can't be read or has none.</summary>
    private IEnumerable<(string? Id, string File, JsonElement Values, int Reading)> Files(string catalog)
    {
        string root = project.FileOf($"{ContentFolder}/{catalog}");
        string name = $"{ContentFolder}/{catalog}/";

        // A folder gives its files with their stamps, which is much quicker than asking for each.
        var files = FoldersUnder(root).Prepend(root)
            .SelectMany(folder => new DirectoryInfo(folder).EnumerateFiles())
            .Where(file => IsRecord(file.Name))
            .OrderBy(file => file.FullName, StringComparer.Ordinal);
        foreach (var file in files)
        {
            // The stamp is taken first, so a change during the read shows as a newer stamp and is read again.
            var stamp = new FileStamp(file.LastWriteTimeUtc, file.Length);
            if (!_known.TryGetValue(file.FullName, out var known) || known.Stamp != stamp)
            {
                known = ReadFile(file.FullName, stamp) with { Reading = ++_readings };
                _known[file.FullName] = known;
            }

            yield return (known.Id, name + file.FullName[(root.Length + 1)..].Replace(Path.DirectorySeparatorChar, '/'), known.Values, known.Reading);
        }
    }

    /// <summary>
    /// Whether the engine takes a file for a record. It skips one whose name starts with a dot, and the settings for how
    /// content is cooked, which are in a <c>cook.json</c> or beside a file, such as in <c>axe.glb.cook.json</c>.
    /// </summary>
    private static bool IsRecord(string name) =>
        name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        && !name.StartsWith('.')
        && name != "cook.json"
        && !name.EndsWith(".cook.json", StringComparison.Ordinal);

    /// <summary>What's in a file, with no id when it can't be read or has none at its top.</summary>
    private static Known ReadFile(string file, FileStamp stamp)
    {
        string? found = null;
        try
        {
            using var json = JsonDocument.Parse(TextFiles.Read(file), JsonFiles.DocumentOptions);
            if (json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("id", out var id)
                && id.ValueKind == JsonValueKind.String
                && id.GetString() is { Length: > 0 } text)
            {
                found = text;
                JsonValues.ReadTexts(json.RootElement);
                return new Known(stamp, text, json.RootElement.Clone());
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Something else may have had it open, so it's read again the next time.
            return new Known(FileStamp.Unread, null, default);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Text with an escape in it that spells none, such as "\ud800", is an InvalidOperationException. A record
            // with one still has its id.
        }

        return new Known(stamp, found, default);
    }

    private sealed record Known(FileStamp Stamp, string? Id, JsonElement Values, int Reading = 0);

    private static IEnumerable<string> FoldersUnder(string folder) => FoldersIn(folder).SelectMany(inside => FoldersUnder(inside).Prepend(inside));

    /// <summary>The folders in a folder but for those whose names start with a dot, which the engine skips too.</summary>
    private static IEnumerable<string> FoldersIn(string folder) =>
        Directory.EnumerateDirectories(folder).Where(inside => !Path.GetFileName(inside).StartsWith('.'));
}
