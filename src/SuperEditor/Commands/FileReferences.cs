using System.Text.Json;
using System.Text.RegularExpressions;
using SuperEditor.Browser;
using SuperEditor.Files;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// Finds what names a file in the content folder, and has it name the file by its new path. It's for before the file is
/// moved: everything is still under its old name then.
/// </summary>
/// <param name="from">The path the file has, from the content folder.</param>
/// <param name="to">The path it gets.</param>
internal sealed partial class FileReferences(CommandCall call, string from, string to)
{
    private const string SchemaKey = "$schema";

    /// <summary>What the schema of the scenes is called, as if they were a catalog.</summary>
    private const string Scenes = "scenes";

    /// <summary>What the game and the content call the file: a scene by its name, and any other file by its path.</summary>
    private readonly string _name = ContentFiles.SceneIn(from) ?? from;

    private readonly string _newName = ContentFiles.SceneIn(to) ?? to;

    private readonly bool _isScene = ContentFiles.SceneIn(from) is not null;

    /// <summary>The records that were changed, by name.</summary>
    public SortedSet<string> Records { get; } = new(StringComparer.Ordinal);

    /// <summary>The scenes that were changed, by name.</summary>
    public SortedSet<string> SceneNames { get; } = new(StringComparer.Ordinal);

    /// <summary>The other files that were changed, by their paths.</summary>
    public SortedSet<string> Files { get; } = new(StringComparer.Ordinal);

    /// <summary>Whether the file has settings of its own beside it, which go where it goes.</summary>
    public bool HasSettings { get; } = call.Values.Exists(ContentFolder.InProject(from + ContentFiles.CookSettings));

    /// <summary>Changes every value that names the file, and the paths in the file itself that count from its folder.</summary>
    public void Change()
    {
        call.Values.ReadTogether(ContentWith(".json").Select(ContentFolder.InProject));
        foreach (var (record, _, texts) in RecordReferences.Holding(call, [_name], _name))
        {
            if (texts.Change(call.Values, record.File, (_, text, schema) => Follow(text, schema)))
            {
                Records.Add(record.Name);
            }
        }

        foreach (string scene in call.Scenes.Names())
        {
            string file = call.Project.NameOf(call.Scenes.FileOf(scene));
            if (RecordReferences.MayHave(call.Values.Text(file)!, [_name]) && (_isScene ? ChangePlaced(file) : ChangeScene(scene, file)))
            {
                SceneNames.Add(scene);
            }
        }

        string[] ends = [ContentFiles.NameOf(from)];
        foreach (string path in ContentWith(".json"))
        {
            string file = ContentFolder.InProject(path);
            CheckKnown(path, file);
            bool goes = NowAt(path) is var now && ContentFolder.Above(now) != ContentFolder.Above(path);
            if ((goes || RecordReferences.MayHave(call.Values.Text(file)!, ends)) && (ChangeSchema(path, file, goes) | ChangePaths(path, file, goes)) && now == path)
            {
                Note(path, file);
            }
        }
    }

    /// <summary>
    /// The lines of code and content that still have the old name, as <c>file:line</c>. Code isn't changed, and of a text in
    /// content that no schema calls a file's name, only a person knows whether it is one.
    /// </summary>
    public IReadOnlyList<string> Mentions()
    {
        string content = call.Project.FileOf(RecordFolder.ContentFolder) + Path.DirectorySeparatorChar;
        var code = FileLines.Code(call.Project).SelectMany(file =>
        {
            // A material's code in the content folder names pictures by their paths from its own folder.
            string name = call.Project.NameOf(file);
            string? path = file.StartsWith(content, StringComparison.Ordinal) ? name[(RecordFolder.ContentFolder.Length + 1)..] : null;
            return FileLines.In(NowIn(name), File.ReadLines(file), line => Says(line) || (path is not null && LeadsHere(path, line)));
        });
        var data = ContentWith(".json").SelectMany(path =>
        {
            string file = ContentFolder.InProject(path);
            return FileLines.In(NowIn(file), LinesOf(file), line => Says(line) && !(_isScene && IsKey(line)));
        });
        var models = _isScene ? [] : ContentWith(".gltf").Where(path => path != from).SelectMany(path =>
            FileLines.In(ContentFolder.InProject(path), File.ReadLines(call.Project.FileOf(ContentFolder.InProject(path))), line => LeadsHere(path, line)));
        return FileLines.Few(code.Concat(data).Concat(models));
    }

    /// <summary>
    /// The lines of the rules for the cook that fit only one of the file's two paths, such as one for <c>icons/**</c> when it
    /// leaves that folder. They're patterns, so whether one should change is for a person to say.
    /// </summary>
    public IReadOnlyList<string> Rules() => FileLines.Few(ContentWith(".json")
        .Where(path => ContentFiles.NameOf(path) == ContentFiles.CookRules)
        .SelectMany(path =>
        {
            string file = ContentFolder.InProject(path);
            string[] texts = [.. RulesIn(path, call.Values.Text(file)!)];
            return FileLines.In(file, LinesOf(file), line => texts.Any(text => line.Contains(text, StringComparison.Ordinal)));
        }));

    /// <summary>
    /// The lines of a material's code that name files by their paths from the folder it was in, when it goes to another.
    /// </summary>
    public IReadOnlyList<string> Beside()
    {
        string folder = ContentFolder.Above(from);
        return !from.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || folder == ContentFolder.Above(to)
            ? []
            : FileLines.Few(FileLines.In(
                ContentFolder.InProject(to),
                File.ReadLines(call.Project.FileOf(ContentFolder.InProject(from))),
                line => ContentFiles.Quoted(line).Any(text => ContentFiles.IsThere(call, RelativePaths.To(folder, text)))));
    }

    /// <summary>
    /// The new text for one that a schema says something of, or null to leave it. The engine has more kinds of names for
    /// files than this knows, so any kind will do that isn't something else's. A part of a model comes after a <c>#</c>.
    /// </summary>
    private string? Follow(string text, FieldSchema schema) => schema.Kind switch
    {
        null or "ref" or "entity" => null,
        "scene" => _isScene && text == _name ? _newName : null,
        _ when _isScene => null,
        _ => text == from ? to : text.StartsWith(from + "#", StringComparison.Ordinal) ? to + text[from.Length..] : null,
    };

    /// <summary>Changes the components of a scene that name the file, which its schema knows.</summary>
    private bool ChangeScene(string scene, string file)
    {
        var read = call.Records.Schema(Scenes, retry: true);
        if (read.Schema is not { } schema)
        {
            string gone = read.Problem is FileNotFoundException or DirectoryNotFoundException ? "is gone" : "can't be read";
            return LinesOf(file).Any(Says)
                ? throw new CommandRefused($"{read.File} {gone}, so which values in the scene {scene} name {from} isn't known. Run the game from its source once, which writes it.")
                : false;
        }

        Parsed(file);
        return new SchemaTexts(schema).Change(call.Values, file, (_, text, field) => Follow(text, field));
    }

    /// <summary>Changes the entities of a scene that place the scene in the file. That's part of the format, so it needs no schema.</summary>
    private bool ChangePlaced(string file)
    {
        var placings = new List<(IReadOnlyList<string>, string)>();
        Look([SceneReader.EntitiesKey], Parsed(file));
        call.Values.SetEach(file, placings);
        return placings.Count > 0;

        void Look(string[] at, JsonElement holder)
        {
            if (holder.ValueKind != JsonValueKind.Object || !holder.TryGetProperty(at[^1], out var entities) || entities.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            foreach (var entity in entities.EnumerateObject().Where(entity => entity.Value.ValueKind == JsonValueKind.Object))
            {
                if (entity.Value.TryGetProperty(SceneReader.SceneKey, out var placed) && JsonValues.TextOf(placed) == _name)
                {
                    placings.Add(([.. at, entity.Name, SceneReader.SceneKey], JsonValues.Text(_newName)));
                }

                Look([.. at, entity.Name, SceneReader.ChildrenKey], entity.Value);
            }
        }
    }

    /// <summary>What a file holds. One that can't be read is refused, as it may name the file.</summary>
    private JsonElement Parsed(string file)
    {
        try
        {
            var value = JsonFiles.Parse(call.Values.Text(file)!);
            JsonValues.ReadTexts(value);
            return value;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw RecordReferences.Unreadable(file, _name);
        }
    }

    /// <summary>Changes the path to a file's schema, when that is the file that moves or it's the other that does.</summary>
    private bool ChangeSchema(string path, string file, bool goes)
    {
        if (!goes && !from.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return JsonValues.TextOf(call.Values.Get(file, [SchemaKey])) is { } text
            && Followed(path, text, goes) is { } followed
            && call.Values.Set(file, [SchemaKey], JsonValues.Text(followed));
    }

    /// <summary>Changes the paths in a file that count from its folder, such as those in a model's own cook settings.</summary>
    private bool ChangePaths(string path, string file, bool goes)
    {
        if (!RelativePaths.AreIn(path))
        {
            return false;
        }

        bool any = false;
        foreach (string key in JsonValues.Keys(call.Values.Get(file, [])).Distinct().Where(key => key != SchemaKey))
        {
            // Not every text is a path, so where it leads has to be there.
            string value = call.Values.Get(file, [key])!;
            any |= call.Values.Set(file, [key], JsonText.ChangeTexts(value, text =>
                ContentFiles.IsThere(call, RelativePaths.To(ContentFolder.Above(path), text)) ? Followed(path, text, goes) : null));
        }

        return any;
    }

    /// <summary>What a path that counts from a file's folder is written as after the move, or null when it stays as it is.</summary>
    private string? Followed(string holder, string text, bool goes)
    {
        string? path = RelativePaths.To(ContentFolder.Above(holder), text);
        return path is null || (path != from && !goes) ? null : RelativePaths.From(ContentFolder.Above(NowAt(holder)), NowAt(path));
    }

    /// <summary>
    /// Refuses when a file has the name in it and no schema at all says what the project's records are, as it may be a record
    /// then. With schemas there, one in a folder without is no record, and its lines are listed.
    /// </summary>
    private void CheckKnown(string path, string file)
    {
        if (!_isScene && path != from && ContentFiles.SceneIn(path) is null && RecordFolder.IsRecord(ContentFiles.NameOf(path)) && !ContentFiles.HasSchemas(call) && LinesOf(file).Any(Says))
        {
            throw new CommandRefused($"{file} has {from} in it, and there are no schemas in {RecordFolder.SchemasFolder} that say whether it names the file. Run the game from its source once, which writes them.");
        }
    }

    /// <summary>Notes a file that was changed as what a person knows it as.</summary>
    private void Note(string path, string file)
    {
        if (ContentFiles.SceneIn(path) is { } scene)
        {
            SceneNames.Add(scene);
        }
        else if (ContentFiles.RecordIn(call, path) is { } record)
        {
            Records.Add(record.Name);
        }
        else
        {
            Files.Add(file);
        }
    }

    /// <summary>
    /// The patterns of a file of rules that fit only one of the two paths, and the paths in it that lead to the file, each
    /// as the file writes it. They all count from its folder.
    /// </summary>
    private IEnumerable<string> RulesIn(string path, string text)
    {
        string folder = ContentFolder.Above(path);
        JsonElement value;
        try
        {
            value = JsonFiles.Parse(text);
            JsonValues.ReadTexts(value);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // The cook says what's wrong with it. A line with the file's own name is still worth a look.
            return [ContentFiles.NameOf(from)];
        }

        IEnumerable<JsonElement> rules = value.ValueKind == JsonValueKind.Object && value.TryGetProperty("rules", out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : [];
        var patterns = rules
            .Where(rule => rule.ValueKind == JsonValueKind.Object)
            .Select(rule => rule.TryGetProperty("match", out var match) ? JsonValues.TextOf(match) : null)
            .OfType<string>()
            .Where(pattern => Fits(pattern, from) != Fits(pattern, to));
        return patterns.Concat(Texts(value).Where(text => RelativePaths.To(folder, text) == from)).Select(JsonValues.Text);

        bool Fits(string pattern, string file) => ContentFolder.IsIn(file, folder)
            && Regex.IsMatch(folder.Length == 0 ? file : file[(folder.Length + 1)..], Pattern(pattern), RegexOptions.Singleline | RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// A rule's pattern as the engine reads it: a star stays inside one part of a path, and two as a whole part cross any
    /// number of them.
    /// </summary>
    private static string Pattern(string pattern) => $"^{Wildcards().Replace(pattern, part => part.Value switch
    {
        "**/" when part.Index == 0 || pattern[part.Index - 1] == '/' => "(?:[^/]+/)*",
        "**" when (part.Index == 0 || pattern[part.Index - 1] == '/') && part.Index + 2 == pattern.Length => ".*",
        "?" => "[^/]",
        ['*', ..] => part.Value.EndsWith('/') ? "[^/]*/" : "[^/]*",
        var plain => Regex.Escape(plain),
    })}$";

    [GeneratedRegex(@"\*\*/|\*+|\?|[^*?]+")]
    private static partial Regex Wildcards();

    private static IEnumerable<string> Texts(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => [value.GetString()!],
        JsonValueKind.Array => value.EnumerateArray().SelectMany(Texts),
        JsonValueKind.Object => value.EnumerateObject().SelectMany(member => Texts(member.Value)),
        _ => [],
    };

    /// <summary>The lines of a JSON file as this command leaves it.</summary>
    private string[] LinesOf(string file) => call.Values.Text(file)!.Split('\n');

    /// <summary>Whether a line has the old name in quotes, alone or with a part of the model after it.</summary>
    private bool Says(string line) => line.Contains(_name, StringComparison.Ordinal) && ContentFiles.Quoted(line).Any(text => text == _name || (!_isScene && text.StartsWith(_name + "#", StringComparison.Ordinal)));

    /// <summary>Whether the old name is only a key on a line, as an entity can be called what a scene is.</summary>
    private bool IsKey(string line) => line.TrimStart().StartsWith(JsonValues.Text(_name) + ":", StringComparison.Ordinal);

    /// <summary>Whether a line has a path in quotes that leads to the file from the folder of the file the line is in.</summary>
    private bool LeadsHere(string path, string line) => (line.Contains(ContentFiles.NameOf(from), StringComparison.Ordinal) || line.Contains('%'))
        && ContentFiles.Quoted(line).Any(text => RelativePaths.To(ContentFolder.Above(path), Uri.UnescapeDataString(text)) == from);

    /// <summary>The path that a file has after the move, which is another one for the file and its settings.</summary>
    private string NowAt(string path) => path == from ? to : HasSettings && path == from + ContentFiles.CookSettings ? to + ContentFiles.CookSettings : path;

    /// <summary>The same for a name from the project's folder.</summary>
    private string NowIn(string file) =>
        ContentFolder.IsIn(file, RecordFolder.ContentFolder) ? ContentFolder.InProject(NowAt(file[(RecordFolder.ContentFolder.Length + 1)..])) : file;

    /// <summary>The files in the content folder that end like this, by their paths in ordinal order.</summary>
    private IEnumerable<string> ContentWith(string extension) => RecordFolder.FoldersFrom(call.Project.FileOf(RecordFolder.ContentFolder))
        .SelectMany(folder => Directory.EnumerateFiles(folder, "*" + extension))
        .Select(file => call.Project.NameOf(file)[(RecordFolder.ContentFolder.Length + 1)..])
        .Where(path => !ContentFiles.NameOf(path).StartsWith('.'))
        .Order(StringComparer.Ordinal);
}
